using BH.Core.Models;
using BH.Shared;
using Unity.Mathematics;
using UnityEngine.Assertions;

namespace BH.GamePlayer.Models.Effects
{
    public struct EffectTimeData
    {
        public float TargetDeltaTime; // 0.05f
        /// <summary> How many seconds of the effect right before the current moment are simulated
        /// at the real step - everything older than that is scrubbed coarsely. Comes from
        /// EffectsGraphicsSettings.MaxScrubTime (0.5s by default). </summary>
        public float MaxScrubTime;

        public float CurrentTime;
        public bool IsPlaying;

        /// <summary> Set from outside when the effect's own data changed under a playhead that
        /// didn't move: what the graph already played is stale, so the next WriteSimulate has to
        /// rewind and replay instead of returning early. </summary>
        public bool ForceResimulate;

        public EffectTimeData(float targetDeltaTime, float maxScrubTime)
        {
            CurrentTime = 0f;
            IsPlaying = true; // by default new spawned effect is playing
            ForceResimulate = false;
            TargetDeltaTime = targetDeltaTime;
            MaxScrubTime = maxScrubTime;
        }
        public void SetSettings(float targetDeltaTime, float maxScrubTime)
        {
            TargetDeltaTime = targetDeltaTime;
            MaxScrubTime = maxScrubTime;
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

            if (ForceResimulate)
            {
                ForceResimulate = false;
                ResetSimulate(ref buffer);
                WalkForwards(ref effectData, ref buffer, targetDeltaTime, maxScrubTime);
                return;
            }
            if (BHMath.Approximately(CurrentTime, effectData.LocalTime)) return; // limit if not applied framerate

            if (CurrentTime < effectData.LocalTime) // move forwards
            {
                // if stopTime not called yet and localTime bypass or equal to stopTime - need call Stop somewhere
                // (switch conditions for optimization)
                if (effectData.HasStopLocalTime && effectData.StopLocalTime <= effectData.LocalTime
                                               && CurrentTime < effectData.StopLocalTime) // check for call stop
                {
                    ForwardSimulate(effectData.StopLocalTime, targetDeltaTime, maxScrubTime, ref buffer);
                    SendStop(ref buffer);
                }

                ForwardSimulate(effectData.LocalTime, targetDeltaTime, maxScrubTime, ref buffer);
            }
            else if (effectData.LocalTime < CurrentTime) // move backwards
            {
                ResetSimulate(ref buffer);
                WalkForwards(ref effectData, ref buffer, targetDeltaTime, maxScrubTime);
            }
        }
        public void Reset()
        {
            CurrentTime = 0f;
            IsPlaying = true;
            ForceResimulate = false;
        }

        /// <summary> Walks from a just-reset CurrentTime up to LocalTime, inserting the stop event
        /// if the path crosses it. Shared by the backward branch and by ForceResimulate - after a
        /// reset both are the same walk, and we always start from 0, therefore there is only one
        /// condition for the event. </summary>
        private void WalkForwards(ref EffectControlData effectData, ref EffectCommandBuffer buffer,
            float targetDeltaTime, float maxScrubTime)
        {
            if (effectData.HasStopLocalTime && effectData.LocalTime > effectData.StopLocalTime) // check for call stop
            {
                ForwardSimulate(effectData.StopLocalTime, targetDeltaTime, maxScrubTime, ref buffer);
                SendStop(ref buffer);
            }
            ForwardSimulate(effectData.LocalTime, targetDeltaTime, maxScrubTime, ref buffer);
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

        /// <summary> Queues the commands taking the effect from CurrentTime to time, then moves
        /// CurrentTime there. </summary>
        private void ForwardSimulate(float time, float targetDeltaTime, float maxScrubTime, ref EffectCommandBuffer buffer)
        {
            var distance = time - CurrentTime;
            if (distance > 0f)
            {
                // The exact zone is SHORTENED rather than coarsened: the tail's step must stay the
                // real one (that is what makes a scrub land where ordinary playback would), so the
                // only way to bound its count is to carry fewer seconds in it and hand the rest to
                // the head, which is quantized anyway.
                var exactZone = math.min(maxScrubTime, MaxStepsPerSegment * targetDeltaTime);
                var tail = math.min(distance, exactZone);
                var head = distance - tail;

                if (head > targetDeltaTime * 0.5f)
                    HeadSimulate(head, targetDeltaTime, maxScrubTime, ref buffer);

                var tailSteps = (uint)math.round(tail / targetDeltaTime);
                buffer.WriteSimulate(targetDeltaTime, tailSteps);
            }
            CurrentTime = time;
        }

        /// <summary> The coarse part - the smallest power-of-two multiple of the real step that
        /// fits the whole head into the step budget, plus one partial step for the remainder. </summary>
        private void HeadSimulate(float head, float targetDeltaTime, float maxScrubTime, ref EffectCommandBuffer buffer)
        {
            var stepBudget = math.min(MaxStepsPerSegment, math.max(1f, math.round(maxScrubTime / targetDeltaTime)));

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
