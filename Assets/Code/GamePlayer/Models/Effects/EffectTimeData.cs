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

            // The stop time snaps too: it is the one value reaching ForwardSimulate from authored data, and
            // off the grid the walk to it is not a whole number of steps, leaving the graph up to half a step
            // behind.
            effectData.LocalTime = math.round(effectData.LocalTime / targetDeltaTime) * targetDeltaTime;
            effectData.StopLocalTime = math.round(effectData.StopLocalTime / targetDeltaTime) * targetDeltaTime;

            // CurrentTime <= 0 means the slot was just reset (new object, or re-acquired): its graph is
            // empty, so this is a replay, not a catch-up. Only a genuinely mid-flight graph walks on the
            // smaller budget.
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
                // A jump further than a particle can live is a replay: everything alive dies inside it
                // anyway, and restarting lands on the real spawn cadence for the same step budget.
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

        // A replay starts LifetimeMax seconds back, not at zero: spawn depends only on that window (Loop
        // gates both spawners). Not reproduced: spawner phase, the graph's totalTime. LifetimeMax = 0 means
        // unknown. Why coarse steps lose randomness: Docs/Architecture/EFFECTS_PLAYBACK.md.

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

            // A stop before the window still fires (the graph is back at zero). Nothing spawns after it and
            // the window is at least one lifetime, so the walk itself is skipped.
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

        // A backward move replays from zero. Coarse head (step quantized to targetDeltaTime * 2^k, aligned to
        // zero, so neighbouring targets share it) plus exact tail of MaxScrubTime seconds: a smooth function
        // of the target.

        // Each step is one VisualEffect.Simulate (a GPU dispatch): the count must not grow with a long frame,
        // or it spirals (EFFECTS_HISTORY.md). Not a no-op at defaults: a backward scrub's exact zone shrinks
        // to 0.2s. The frame cap is EffectCommandBuffer.MaxStepsPerFrame.

        /// <summary> Hard ceiling on Simulate steps one segment may queue, whatever the frame rate,
        /// the screen or the distance. </summary>
        public const uint MaxStepsPerSegment = 10;

        // Every replay (edit, backward scrub, long jump, re-acquired slot) takes this settings-driven budget:
        // the graph rebuilds from empty, so each step is a spawn cohort. The catch-up budget below is a
        // constant, not a quality knob. Details: Docs/Architecture/EFFECTS_PLAYBACK.md.

        /// <summary> Queues the commands taking the effect from CurrentTime to time, then moves
        /// CurrentTime there. </summary>
        private void ForwardSimulate(float time, float targetDeltaTime, float maxScrubTime,
            uint stepBudget, ref EffectCommandBuffer buffer)
        {
            var distance = time - CurrentTime;
            if (distance > 0f)
            {
                // The exact zone is SHORTENED, not coarsened: the tail's step must stay the real one to land
                // where ordinary playback would, so fewer seconds go in it and the head takes the rest.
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
