using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.VFX;

namespace BH.GamePlayer.Models.Effects
{
    /// <summary> One VisualEffect.Simulate call - a step size and how many steps of it. </summary>
    public struct EffectSimulateSegment
    {
        public float StepDeltaTime;
        public uint StepCount;

        /// <summary> The time this segment advances the graph by - the quantity compression has to
        /// preserve. </summary>
        public float Duration => StepDeltaTime * StepCount;
    }

    // A scrub is no longer at most two Simulate calls. EffectTimeData splits every time segment
    // into a coarse head plus an exact tail, and a stop event splits the path in two on top of
    // that, so one frame can legitimately queue six segments.
    //
    // The stop position is stored biased by one (0 = no stop) rather than as a plain index,
    // because RenderEffectSimulateJob builds this struct with new()/default and a raw index would
    // read zero as "send the stop before the very first segment".

    /// <summary> Simulation commands one effect slot replays on the main thread this frame - built
    /// inside RenderEffectSimulateJob, played back by EffectsProvider. </summary>
    public struct EffectCommandBuffer
    {
        public const int MaxSegments = 8;
        
        // The per-frame budget itself lives in EffectsGraphicsSettings.FrameStepBudget and reaches
        // GetCompression through EffectsProvider - it is the phone lever for what the worst effect
        // frame costs. What stays here is the floor it cannot go below, since it is a property of
        // this buffer rather than a setting: compression never takes a segment under one step, and a
        // segment boundary is a stop event or a step-size change, so merging across one would move
        // the event. Normal playback sits far below any sane budget (an effect at the shipped 50 Hz
        // step advances on roughly every third 60 fps frame) - it only engages on replays and
        // catch-ups.

        private FixedList128Bytes<EffectSimulateSegment> _segments;
        private int _stopSegmentIndex;
        private int _totalSteps;

        public bool SendReinit;

        private static readonly int StopEventId = Shader.PropertyToID("OnStop");

        public int Count => _segments.Length;
        public bool HasStop => _stopSegmentIndex > 0;
        public EffectSimulateSegment GetSegment(int index) => _segments[index];

        /// <summary> Simulate steps this buffer will dispatch uncompressed - what the frame budget
        /// is measured against. </summary>
        public int TotalSteps => _totalSteps;

        public void WriteReinit()
        {
            SendReinit = true;
        }

        /// <summary> Sends OnStop before whatever segment is written next. </summary>
        public void WriteStop()
        {
            _stopSegmentIndex = _segments.Length + 1;
        }
        public void WriteSimulate(float stepDeltaTime, uint stepCount)
        {
            if (stepCount == 0) return;
            if (_segments.Length >= MaxSegments) return;

            _segments.Add(new EffectSimulateSegment
            {
                StepDeltaTime = stepDeltaTime,
                StepCount = stepCount,
            });
            _totalSteps += (int)stepCount;
        }
        public void Reset()
        {
            _segments.Clear();
            _stopSegmentIndex = 0;
            _totalSteps = 0;
            SendReinit = false;
        }

        /// <summary> How much every segment of this frame has to shrink for the pool to fit its
        /// step budget - 1 when it already does. One factor for the whole pool, so the outcome
        /// depends on the frame's total demand and not on which slot is played back first. </summary>
        public static float GetCompression(int totalSteps, int stepBudget)
        {
            if (totalSteps <= stepBudget || totalSteps <= 0) return 1f;
            return stepBudget / (float)totalSteps;
        }

        /// <summary> Fewer, longer steps covering the same duration. Never drops below one step, so
        /// a segment is coarsened, never lost. </summary>
        public static EffectSimulateSegment Compress(EffectSimulateSegment segment, float compression)
        {
            if (compression >= 1f || segment.StepCount <= 1) return segment;

            // Explicit half-up rather than math.round, which rounds half to EVEN - that would make
            // the result depend on the step count's parity (10 x 0.25 -> 2, but 14 x 0.25 -> 4).
            var count = (uint)math.max(1f, math.floor(segment.StepCount * compression + 0.5f));
            if (count >= segment.StepCount) return segment;

            return new EffectSimulateSegment
            {
                StepDeltaTime = segment.Duration / count,
                StepCount = count,
            };
        }

        public void Playback(VisualEffect effect, float compression = 1f)
        {
            if (SendReinit) effect.Reinit();

            var stopIndex = _stopSegmentIndex - 1;
            for (var index = 0; index < _segments.Length; index++)
            {
                if (index == stopIndex) effect.SendEvent(StopEventId);

                var segment = Compress(_segments[index], compression);
                effect.Simulate(segment.StepDeltaTime, segment.StepCount);
            }
            // A stop queued past the last segment still has to fire - it happens whenever the walk
            // reaches the stop time exactly and has nothing left to simulate after it.
            if (stopIndex == _segments.Length) effect.SendEvent(StopEventId);
        }
    }
}
