using BH.Core.Models;
using BH.Shared;
using Unity.Mathematics;
using UnityEngine.Assertions;

namespace BH.GamePlayer.Models.Effects
{
    public struct EffectTimeData
    {
        /// <summary> One simulation step, from EffectsGraphicsSettings (0.02s at the shipped fixed
        /// 50 Hz). Every Simulate the pool issues is a multiple of it. </summary>
        public float TargetDeltaTime;
        /// <summary> How many seconds of the effect right before the current moment are simulated
        /// at the real step - everything older than that is scrubbed coarsely. Comes from
        /// EffectsGraphicsSettings.MaxScrubTime (0.5s by default). </summary>
        public float MaxScrubTime;

        /// <summary> Steps one replay segment may queue, from EffectsGraphicsSettings
        /// .ReplayStepBudget (bounded by the SDK's EffectRules.ReplayStepBudget_Min/_Max) - see the
        /// block above MaxStepsPerSegment. </summary>
        public uint ReplayStepBudget;

        public float CurrentTime;
        public bool IsPlaying;

        /// <summary> Set from outside when the effect's own data changed under a playhead that
        /// didn't move: what the graph already played is stale, so the next WriteSimulate has to
        /// rewind and replay instead of returning early. </summary>
        public bool ForceResimulate;

        public EffectTimeData(float targetDeltaTime, float maxScrubTime, uint replayStepBudget)
        {
            CurrentTime = 0f;
            IsPlaying = true; // by default new spawned effect is playing
            ForceResimulate = false;
            TargetDeltaTime = targetDeltaTime;
            MaxScrubTime = maxScrubTime;
            ReplayStepBudget = replayStepBudget;
        }
        public void SetSettings(float targetDeltaTime, float maxScrubTime, uint replayStepBudget)
        {
            TargetDeltaTime = targetDeltaTime;
            MaxScrubTime = maxScrubTime;
            ReplayStepBudget = replayStepBudget;
        }

        public void WriteSimulate(ref EffectControlData effectData, ref EffectCommandBuffer buffer, ref FrameData frameData)
        {
            Assert.IsTrue(effectData.LocalTime >= 0f, $"Can't simulate negative localTime: {effectData.LocalTime}");

            var speed = math.abs(frameData.Speed);
            var targetDeltaTime = TargetDeltaTime * speed;
            var maxScrubTime = MaxScrubTime * speed;

            // Snapping to the global timeline. The stop time goes with it, and that is not cosmetic:
            // it is the one time value that reaches ForwardSimulate straight from authored data, so
            // off the grid it makes the walk up to it cover a distance that is not a whole number of
            // steps. The tail rounds, CurrentTime is assigned the full target either way, and the
            // graph ends up behind what this struct believes it played by up to half a step.
            effectData.LocalTime = math.round(effectData.LocalTime / targetDeltaTime) * targetDeltaTime;
            effectData.StopLocalTime = math.round(effectData.StopLocalTime / targetDeltaTime) * targetDeltaTime;

            // A slot sitting at zero has just been reset - it was handed a new object, or it left the
            // frame and came back (AcquireSlot/ReleaseSlot) - so its graph is empty and everything
            // ahead of it is spawn, exactly like a replay. Catching that up on the playback budget is
            // what made an object scrubbed out of its span and back in come back segmented. Only a
            // graph that is genuinely mid-flight walks on the smaller budget, where one coarse step
            // costs one gap in an already-running stream rather than rebuilding every cohort in it.
            var forwardBudget = CurrentTime <= 0f
                ? ReplayStepBudget
                : GetPlaybackStepBudget(targetDeltaTime, maxScrubTime);

            if (ForceResimulate)
            {
                ForceResimulate = false;
                ResetSimulate(ref buffer);
                WalkForwards(ref effectData, ref buffer, targetDeltaTime, maxScrubTime,
                    ReplayStepBudget);
                return;
            }
            if (BHMath.Approximately(CurrentTime, effectData.LocalTime)) return; // limit if not applied framerate

            if (CurrentTime < effectData.LocalTime) // move forwards
            {
                // A jump forwards further than a particle can live is cheaper AND truer as a replay:
                // everything currently alive dies inside the jump anyway, so walking the distance
                // only buys a few coarse spawn bursts, while restarting lands on the real spawn
                // cadence for the same step budget.
                if (effectData.LocalTime - CurrentTime > GetReplayWindow(ref effectData, targetDeltaTime))
                {
                    ResetSimulate(ref buffer);
                    WalkForwards(ref effectData, ref buffer, targetDeltaTime, maxScrubTime, ReplayStepBudget);
                    return;
                }

                // if stopTime not called yet and localTime bypass or equal to stopTime - need call Stop somewhere
                // (switch conditions for optimization)
                if (effectData.HasStopLocalTime && effectData.StopLocalTime <= effectData.LocalTime
                                               && CurrentTime < effectData.StopLocalTime) // check for call stop
                {
                    ForwardSimulate(effectData.StopLocalTime, targetDeltaTime, maxScrubTime,
                        forwardBudget, ref buffer);
                    SendStop(ref buffer);
                }

                ForwardSimulate(effectData.LocalTime, targetDeltaTime, maxScrubTime,
                    forwardBudget, ref buffer);
            }
            else if (effectData.LocalTime < CurrentTime) // move backwards
            {
                ResetSimulate(ref buffer);
                WalkForwards(ref effectData, ref buffer, targetDeltaTime, maxScrubTime, ReplayStepBudget);
            }
        }
        public void Reset()
        {
            CurrentTime = 0f;
            IsPlaying = true;
            ForceResimulate = false;
        }

        // A replay does NOT have to start at zero, and starting there is what made an edit under a
        // parked playhead look nothing like ordinary playback. The graph's spawn is a property of
        // the last LifetimeMax seconds and of nothing before them: a particle older than its own
        // lifetime is gone, and the two spawners the level's graph ships are the whole vocabulary -
        // Loop gates both of them (a constant rate when set, one burst at zero when not, see the
        // asset's Loop parameter feeding VFXSpawnerConstantRate directly and VFXSpawnerBurst through
        // a LogicalNot). So a looping effect's window is stationary and can start anywhere, while a
        // one-shot past its own lifetime has nothing left to show at all.
        //
        // The step budget then buys precision instead of dead history: the same ~20 dispatches
        // covering 2 seconds rather than the 20 the playhead's whole travel used to be spread over.
        // Since VFX Graph spawns a whole Simulate step's worth of particles at one age, a coarse
        // step is exactly what collapses a stream into same-age packets - which reads on screen as
        // the effect having lost its randomness, though the graph's own per-particle draws were
        // never the problem.
        //
        // The two things the shortcut does NOT reproduce are the spawner's phase and the graph's
        // internal totalTime, both of which a stationary loop cannot show and a one-shot never
        // reaches. LifetimeMax = 0 means "not known" and keeps the old full replay.

        /// <summary> How far back a replay has to reach for the result to match ordinary playback -
        /// infinite when the effect's lifetime is unknown. </summary>
        private static float GetReplayWindow(ref EffectControlData effectData, float targetDeltaTime)
        {
            if (effectData.LifetimeMax <= 0f) return float.PositiveInfinity;

            // One step of slack: a particle born on the window's own edge must still be inside it.
            return effectData.LifetimeMax + targetDeltaTime;
        }

        /// <summary> Where a replay starts: zero while the whole history fits the window, the
        /// window's own left edge for a looping effect, and the target itself for a one-shot that
        /// has already outlived its particles - that one replays nothing and draws nothing. </summary>
        private static float GetReplayStart(ref EffectControlData effectData, float window)
        {
            if (window >= effectData.LocalTime) return 0f;
            return effectData.Loop ? effectData.LocalTime - window : effectData.LocalTime;
        }

        /// <summary> Walks from the replay start up to LocalTime, inserting the stop event if the
        /// path crosses it. Shared by the backward branch, by a long forward jump and by
        /// ForceResimulate - after a reset all three are the same walk. </summary>
        private void WalkForwards(ref EffectControlData effectData, ref EffectCommandBuffer buffer,
            float targetDeltaTime, float maxScrubTime, uint stepBudget)
        {
            var window = GetReplayWindow(ref effectData, targetDeltaTime);
            CurrentTime = GetReplayStart(ref effectData, window);

            // The stop still has to fire when it happened before the window: the graph is back at
            // zero and nothing has stopped it yet. Nothing spawns after it either, and the window is
            // at least one lifetime long, so whatever the stop cut off is already dead - the walk
            // itself is skipped rather than played out into an empty result.
            if (effectData.HasStopLocalTime && effectData.StopLocalTime <= CurrentTime)
            {
                SendStop(ref buffer);
                CurrentTime = effectData.LocalTime;
                return;
            }

            if (effectData.HasStopLocalTime && effectData.LocalTime > effectData.StopLocalTime) // check for call stop
            {
                ForwardSimulate(effectData.StopLocalTime, targetDeltaTime, maxScrubTime, stepBudget, ref buffer);
                SendStop(ref buffer);
            }
            ForwardSimulate(effectData.LocalTime, targetDeltaTime, maxScrubTime, stepBudget, ref buffer);
        }

        private void ResetSimulate(ref EffectCommandBuffer buffer)
        {
            buffer.WriteReinit();
            Reset();
        }

        // A backward move replays from zero (Reinit rewinds the graph), so the distance covered
        // here grows with the playhead, not with how far the playhead moved - "scrubbing a little"
        // backwards still means simulating everything from the effect's own start. Splitting that
        // into a coarse head and an exact tail is what makes the result a smooth function of the
        // target time: the tail always carries the last MaxScrubTime seconds at the real step, and
        // the head's step is quantized to targetDeltaTime * 2^k and aligned to zero, so two
        // neighbouring targets share the same head commands. The path this replaced stretched one
        // step by (distance / maxScrubTime), which made every frame of a backward scrub a different
        // simulation and shuffled the particles at random.

        // Every step here is one full VisualEffect.Simulate, i.e. one GPU compute dispatch inside
        // this frame - so the step COUNT is a GPU workload, and it must not be derived from anything
        // that can grow. Both budgets used to be maxScrubTime / targetDeltaTime, which is 25 at the
        // shipped defaults (EffectsGraphicsSettings: Fixed 50 Hz, MaxScrubTime 0.5) and 60 on a
        // 120 Hz screen under FramerateTarget.ScreenHz. Worse, the count then feeds back on itself:
        // a long frame means a longer distance, which means more steps, which makes the next frame
        // longer still. Measured on an Adreno 618 that spiral goes 3 good frames -> one 394 ms frame
        // at 51 dispatches -> command submission refused (EPROTO) -> GPU out of memory, within half
        // a second of the effects going live.
        //
        // The cap costs precision only while catching up, which is exactly when precision is
        // invisible: the same time span is covered by fewer, longer steps. It is deliberately NOT a
        // no-op at the defaults - it shortens the exact zone of a backward scrub from 0.5s to 0.2s,
        // which is a visual trade taken knowingly. This bounds ONE segment; the frame as a whole is
        // bounded separately, by EffectCommandBuffer.MaxStepsPerFrame.

        /// <summary> Hard ceiling on Simulate steps one segment may queue, whatever the frame rate,
        /// the screen or the distance. </summary>
        public const uint MaxStepsPerSegment = 10;

        // Every replay - an edit's, a backward scrub's, a long jump's, a re-acquired slot's - gets
        // this one instead, and the distinction is not "how often does it happen" but WHAT A COARSE
        // STEP COSTS in each case. A replay rebuilds the graph from an empty state, so every one of
        // its steps is a spawn cohort: quantize them and the whole stream comes back as that many
        // visible packets (10 of them at the shipped 50 Hz step, which is exactly the reported
        // "segmented into chunks"). A catch-up on a graph that is already mid-flight spends its
        // coarse step on ONE gap in a stream that is otherwise intact, which is why that path keeps
        // the smaller budget and its feedback-spiral protection intact.
        //
        // Since the replay distance is now bounded by the lifetime window rather than by the
        // playhead, this budget buys a real step for any ordinary effect (a 2-3s lifetime replays
        // exactly), and for a long-lived one it still holds the cohort DENSITY constant - the step
        // grows with the lifetime it is spread over, so the result looks the same at any lifetime.
        // The frame as a whole stays bounded regardless: many slots replaying at once (a scrub
        // across a busy frame, ForceRefreshAll on Undo/Redo) are compressed back into the pool's own
        // per-frame budget (EffectsGraphicsSettings.FrameStepBudget).
        //
        // That is why the replay budget is the field above and settings-driven, while this one is a
        // constant: a device that cannot afford the accuracy lowers the first, and the second is not
        // a quality knob at all.

        /// <summary> Queues the commands taking the effect from CurrentTime to time, then moves
        /// CurrentTime there. </summary>
        private void ForwardSimulate(float time, float targetDeltaTime, float maxScrubTime,
            uint stepBudget, ref EffectCommandBuffer buffer)
        {
            var distance = time - CurrentTime;
            if (distance > 0f)
            {
                // The exact zone is SHORTENED rather than coarsened: the tail's step must stay the
                // real one (that is what makes a scrub land where ordinary playback would), so the
                // only way to bound its count is to carry fewer seconds in it and hand the rest to
                // the head, which is quantized anyway.
                var exactZone = math.min(maxScrubTime, stepBudget * targetDeltaTime);
                var tail = math.min(distance, exactZone);
                var head = distance - tail;

                if (head > targetDeltaTime * 0.5f)
                    HeadSimulate(head, targetDeltaTime, maxScrubTime, stepBudget, ref buffer);

                var tailSteps = (uint)math.round(tail / targetDeltaTime);
                buffer.WriteSimulate(targetDeltaTime, tailSteps);
            }
            CurrentTime = time;
        }

        /// <summary> The playback ceiling: the hard cap, further lowered when the exact zone itself
        /// is shorter than that many steps - a head has no business costing more than the tail. A
        /// resimulate deliberately does not go through here. </summary>
        private static uint GetPlaybackStepBudget(float targetDeltaTime, float maxScrubTime)
        {
            return (uint)math.min(MaxStepsPerSegment, math.max(1f, math.round(maxScrubTime / targetDeltaTime)));
        }

        /// <summary> The coarse part - the smallest power-of-two multiple of the real step that
        /// fits the whole head into the step budget, plus one partial step for the remainder. </summary>
        private void HeadSimulate(float head, float targetDeltaTime, float maxScrubTime,
            uint stepBudget, ref EffectCommandBuffer buffer)
        {
            var step = targetDeltaTime;
            while (head / step > stepBudget) step *= 2f;

            var fullSteps = (uint)math.floor(head / step);
            if (fullSteps > 0) buffer.WriteSimulate(step, fullSteps);

            var remainder = head - fullSteps * step;
            if (remainder > targetDeltaTime * 0.5f) buffer.WriteSimulate(remainder, 1);
        }

        private void SendPlay(ref EffectCommandBuffer buffer)
        {
            if (IsPlaying) return;
            // buffer.WritePlay();
            IsPlaying = true;
        }
        private void SendStop(ref EffectCommandBuffer buffer)
        {
            if (!IsPlaying) return;
            buffer.WriteStop();
            IsPlaying = false;
        }
    }
}
