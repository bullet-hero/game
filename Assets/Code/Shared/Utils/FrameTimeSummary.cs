using System;
using System.Collections.Generic;
using System.Globalization;

namespace BH.Shared.Utils
{
    // Percentiles, not an average: an average cannot tell smooth from torn. The 20 ms / 33.4 ms
    // thresholds are absolute and match the numbers CAMERA_LETTERBOX_HISTORY.md reads captures in.

    /// <summary> What one run of frame times looked like, in milliseconds. </summary>
    public readonly struct FrameTimeSummary
    {
        /// <summary> A frame slower than this missed a 60 Hz vsync. </summary>
        public const float SlowMs = 20f;

        /// <summary> A frame slower than this missed two. </summary>
        public const float HitchMs = 33.4f;

        public readonly int Count;
        public readonly float AverageMs;
        public readonly float MedianMs;
        public readonly float P95Ms;
        public readonly float P99Ms;
        public readonly float MaxMs;

        /// <summary> Frames slower than <see cref="SlowMs"/>. </summary>
        public readonly int Slow;

        /// <summary> Frames slower than <see cref="HitchMs"/>. </summary>
        public readonly int Hitches;

        /// <summary> Frames per second implied by <see cref="AverageMs"/>; zero on an empty run. </summary>
        public float Fps => AverageMs > 0f ? 1000f / AverageMs : 0f;

        public FrameTimeSummary(int count, float averageMs, float medianMs, float p95Ms, float p99Ms,
            float maxMs, int slow, int hitches)
        {
            Count = count;
            AverageMs = averageMs;
            MedianMs = medianMs;
            P95Ms = p95Ms;
            P99Ms = p99Ms;
            MaxMs = maxMs;
            Slow = slow;
            Hitches = hitches;
        }

        /// <summary> Summarizes frame times given in SECONDS. <paramref name="scratch"/> is sorted in
        /// place and may be reused between calls; <paramref name="samples"/> is left untouched. </summary>
        public static FrameTimeSummary Resolve(IReadOnlyList<float> samples, List<float> scratch)
        {
            if (samples == null) throw new ArgumentNullException(nameof(samples));
            if (scratch == null) throw new ArgumentNullException(nameof(scratch));

            var count = samples.Count;
            if (count == 0) return default;

            scratch.Clear();
            var sum = 0.0;
            var slow = 0;
            var hitches = 0;

            for (var i = 0; i < count; i++)
            {
                var ms = samples[i] * 1000f;
                scratch.Add(ms);
                sum += ms;
                if (ms > SlowMs) slow++;
                if (ms > HitchMs) hitches++;
            }

            scratch.Sort();

            return new FrameTimeSummary(count, (float)(sum / count), Rank(scratch, 0.5f),
                Rank(scratch, 0.95f), Rank(scratch, 0.99f), scratch[count - 1], slow, hitches);
        }

        /// <summary> Nearest-rank percentile of an ascending list: the smallest sample that at least
        /// <paramref name="fraction"/> of the run does not exceed. </summary>
        private static float Rank(List<float> sorted, float fraction)
        {
            // The epsilon absorbs float rounding: 0.99f * 100 is 99.0000038, whose ceiling would
            // skip a whole rank.
            var index = (int)Math.Ceiling(fraction * (double)sorted.Count - 1e-4) - 1;
            return sorted[Math.Clamp(index, 0, sorted.Count - 1)];
        }

        /// <summary> One log line, invariant of the culture so two devices' logs read the same. </summary>
        public override string ToString() => string.Format(CultureInfo.InvariantCulture,
            "n {0}, avg {1:0.0} ms ({2:0.0} fps), p50 {3:0.0}, p95 {4:0.0}, p99 {5:0.0}, max {6:0.0}, " +
            ">{7:0} ms {8} ({9:0.0}%), >{10:0.#} ms {11}",
            Count, AverageMs, Fps, MedianMs, P95Ms, P99Ms, MaxMs,
            SlowMs, Slow, Count > 0 ? 100f * Slow / Count : 0f, HitchMs, Hitches);
    }
}
