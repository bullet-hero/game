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

            // snapping to global timeline
            effectData.LocalTime = math.round(effectData.LocalTime / targetDeltaTime) * targetDeltaTime;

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

        /// <summary> Queues the commands taking the effect from CurrentTime to time, then moves
        /// CurrentTime there. </summary>
        private void ForwardSimulate(float time, float targetDeltaTime, float maxScrubTime, ref EffectCommandBuffer buffer)
        {
            var distance = time - CurrentTime;
            if (distance > 0f)
            {
                var tail = math.min(distance, maxScrubTime);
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
            var stepBudget = math.max(1f, math.round(maxScrubTime / targetDeltaTime));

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
