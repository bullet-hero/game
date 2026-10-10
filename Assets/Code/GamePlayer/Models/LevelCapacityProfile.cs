using System;
using Unity.Mathematics;
using UnityEngine;

namespace BH.GamePlayer.Models
{
    /// <summary>
    /// Per-platform capacity policy for the per-frame buffers. Holds the parameters of the hard maximum; the
    /// ceiling itself is derived from the device (see GetMaximum).
    /// </summary>
    [Serializable]
    public class LevelCapacityProfile
    {
        [Tooltip("Startup capacities. Also the proportion the derived maximum keeps - a device with " +
                 "twice the memory budget gets twice of each of these, not twice of one of them.")]
        [SerializeField] private FrameCapacities _recommended = new(1024, 768, 512, 256, 128, 16);

        [Tooltip("Never allocate above this, no matter how much memory the device reports.")]
        [SerializeField] private FrameCapacities _absoluteMax = new(65536, 49152, 32768, 4096, 2048, 64);

        [Tooltip("Rough cost of a single slot in bytes, including the GameObject/entity it owns " +
                 "(a VFX or text slot is orders of magnitude heavier than an instance slot). " +
                 "Only the ratios between these matter for the derived maximum.")]
        [SerializeField] private FrameCapacities _bytesPerElement = new(256, 1024, 1024, 16384, 4096, 2048);

        [Tooltip("Share of system memory the per-frame buffers may occupy at their derived maximum.")]
        [Range(0.01f, 1f)]
        [SerializeField] private float _memoryBudgetRatio = 0.25f;

        [Tooltip("How much headroom an emergency reallocation takes on top of what the frame " +
                 "actually demanded, so a slowly growing level doesn't reallocate every frame.")]
        [Min(1f)]
        [SerializeField] private float _growthFactor = 1.5f;

        // An asset saved before this class existed deserializes all-zero and would reallocate constantly, so
        // an unconfigured profile falls back to these: a safe floor, not the real numbers.
        private static readonly FrameCapacities FallbackRecommended = new(1024, 768, 512, 256, 128, 16);
        private static readonly FrameCapacities FallbackAbsoluteMax = new(65536, 49152, 32768, 4096, 2048, 64);
        private static readonly FrameCapacities FallbackBytesPerElement = new(256, 1024, 1024, 16384, 4096, 2048);
        private const float FallbackMemoryBudgetRatio = 0.25f;

        // The shape families are checked too: an older profile deserializes them as 0 while Instances looks
        // configured, and a zero shape capacity reallocates on the first drawing frame, forever.

        private bool IsConfigured => _recommended.Instances > 0 && _bytesPerElement.Instances > 0
                                     && _recommended.ShapesOpaque > 0 && _recommended.ShapesTransparent > 0;

        public FrameCapacities Recommended =>
            IsConfigured ? FrameCapacities.Max(_recommended, FrameCapacities.Min) : FallbackRecommended;
        public FrameCapacities AbsoluteMax =>
            FrameCapacities.Max(IsConfigured ? _absoluteMax : FallbackAbsoluteMax, Recommended);
        
        public float GrowthFactor => math.max(_growthFactor, 1f);

        /// <summary>
        /// Derives the hard ceiling from the device memory: budget / recommended cost is one factor that
        /// scales every family uniformly, so none claims the budget alone.
        /// </summary>
        /// <param name="systemMemoryMb">SystemInfo.systemMemorySize (megabytes).</param>
        public FrameCapacities GetMaximum(int systemMemoryMb)
        {
            var recommended = Recommended;
            var bytesPerElement = IsConfigured ? _bytesPerElement : FallbackBytesPerElement;
            var ratio = IsConfigured ? _memoryBudgetRatio : FallbackMemoryBudgetRatio;

            var recommendedBytes = recommended.GetTotalBytes(bytesPerElement);
            if (recommendedBytes <= 0) return AbsoluteMax;

            var budgetBytes = math.max(systemMemoryMb, 0) * 1024.0 * 1024.0 * ratio;
            var factor = (float)(budgetBytes / recommendedBytes);

            var scaled = FrameCapacities.Scale(recommended, factor);
            return FrameCapacities.Clamp(scaled, recommended, AbsoluteMax);
        }
    }
}
