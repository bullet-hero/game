using System;

namespace BH.Shared.Utils
{
    /// <summary> One window's worth of frame timings, resolved together so a reader never sees an
    /// average and a minimum measured over different sets of samples. </summary>
    public readonly struct FrameTimeStats
    {
        /// <summary> How many samples the window held. Zero means nothing was ever added. </summary>
        public readonly int Count;

        /// <summary> Mean frame time, in seconds. Zero on an empty window. </summary>
        public readonly float Average;
        public readonly float Min;
        public readonly float Max;

        /// <summary> Frames per second implied by <see cref="Average"/>. Zero on an empty window,
        /// which is also what a caller should show rather than dividing by zero itself. </summary>
        public float Fps => Average > 0f ? 1f / Average : 0f;

        public FrameTimeStats(int count, float average, float min, float max)
        {
            Count = count;
            Average = average;
            Min = min;
            Max = max;
        }
    }

    // A time window, not a sample count: a fixed count is a different span at every framerate.
    // Add is O(1), Resolve O(window) and rewrites the running sum exactly, so float drift never
    // outlives one refresh interval.

    /// <summary>
    /// Rolling window of frame times over a fixed duration, on one preallocated ring buffer: nothing
    /// allocates after construction, so the readout cannot show up in the numbers it measures.
    /// </summary>
    public class FrameTimeSampler
    {
        private readonly float[] _samples;
        private readonly float _windowSeconds;

        private int _start;
        private int _count;
        private float _sum;

        /// <summary> Length of the window, in seconds. </summary>
        public float WindowSeconds => _windowSeconds;

        /// <summary> How many samples the window currently holds. </summary>
        public int Count => _count;

        /// <param name="windowSeconds"> How far back the window reaches. Must be positive. </param>
        /// <param name="maxSamples"> Hard cap on retained samples, so an absurd framerate cannot grow
        /// the buffer without bound - the window shortens instead. Must be positive. </param>
        public FrameTimeSampler(float windowSeconds = 1f, int maxSamples = 512)
        {
            if (windowSeconds <= 0f)
                throw new ArgumentOutOfRangeException(nameof(windowSeconds));
            if (maxSamples <= 0)
                throw new ArgumentOutOfRangeException(nameof(maxSamples));

            _windowSeconds = windowSeconds;
            _samples = new float[maxSamples];
        }

        /// <summary> Adds one frame's duration, dropping whatever fell out of the window. Non-positive
        /// and non-finite values are ignored: a paused editor, a load hitch resolved by a zero delta or
        /// a NaN would each poison every statistic derived from the window. </summary>
        public void Add(float deltaTime)
        {
            if (!(deltaTime > 0f) || float.IsInfinity(deltaTime)) return;

            if (_count == _samples.Length)
                DropOldest();

            _samples[(_start + _count) % _samples.Length] = deltaTime;
            _count++;
            _sum += deltaTime;

            // The newest sample always stays, even when it alone exceeds the window - a single 3-second
            // freeze must read as a 3-second frame, not as an empty window.
            while (_count > 1 && _sum > _windowSeconds)
                DropOldest();
        }

        /// <summary> Forgets every sample - use when the measurement would be meaningless across the
        /// gap (a screen swap, a level load). </summary>
        public void Clear()
        {
            _start = 0;
            _count = 0;
            _sum = 0f;
        }

        /// <summary> Average, minimum and maximum over the current window. </summary>
        public FrameTimeStats Resolve()
        {
            if (_count == 0) return new FrameTimeStats();

            var sum = 0f;
            var min = float.MaxValue;
            var max = float.MinValue;

            for (var i = 0; i < _count; i++)
            {
                var sample = _samples[(_start + i) % _samples.Length];
                sum += sample;
                if (sample < min) min = sample;
                if (sample > max) max = sample;
            }

            _sum = sum;
            return new FrameTimeStats(_count, sum / _count, min, max);
        }

        private void DropOldest()
        {
            _sum -= _samples[_start];
            _start = (_start + 1) % _samples.Length;
            _count--;
        }
    }
}
