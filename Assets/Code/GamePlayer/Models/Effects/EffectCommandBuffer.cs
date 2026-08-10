using Unity.Collections;
using UnityEngine;
using UnityEngine.VFX;

namespace BH.GamePlayer.Models.Effects
{
    /// <summary> One VisualEffect.Simulate call - a step size and how many steps of it. </summary>
    public struct EffectSimulateSegment
    {
        public float StepDeltaTime;
        public uint StepCount;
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

        private FixedList128Bytes<EffectSimulateSegment> _segments;
        private int _stopSegmentIndex;

        public bool SendReinit;

        private static readonly int StopEventId = Shader.PropertyToID("OnStop");

        public int Count => _segments.Length;
        public bool HasStop => _stopSegmentIndex > 0;
        public EffectSimulateSegment GetSegment(int index) => _segments[index];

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
        }
        public void Reset()
        {
            _segments.Clear();
            _stopSegmentIndex = 0;
            SendReinit = false;
        }

        public void Playback(VisualEffect effect)
        {
            if (SendReinit) effect.Reinit();

            var stopIndex = _stopSegmentIndex - 1;
            for (var index = 0; index < _segments.Length; index++)
            {
                if (index == stopIndex) effect.SendEvent(StopEventId);

                var segment = _segments[index];
                effect.Simulate(segment.StepDeltaTime, segment.StepCount);
            }
            // A stop queued past the last segment still has to fire - it happens whenever the walk
            // reaches the stop time exactly and has nothing left to simulate after it.
            if (stopIndex == _segments.Length) effect.SendEvent(StopEventId);
        }
    }
}
