using System;
using Unity.Mathematics;
using UnityEngine;

namespace BH.GamePlayer.Models
{
    /// <summary>
    /// Per-platform capacity policy for the per-frame buffers. Holds the *parameters* of the hard
    /// maximum, not the maximum itself - the actual ceiling is derived from the device the game is
    /// running on (see GetMaximum), so the same asset works on a 4 GB phone and a 64 GB desktop.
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

        // An asset saved before this class existed deserializes into an all-zero profile (Unity has
        // nothing to read the fields from). Zero capacities would technically still run - everything
        // clamps to FrameCapacities.Min and grows from there - but only by reallocating constantly,
        // so an unconfigured profile falls back to these instead. Configure the real numbers on the
        // asset; these are just a safe floor.
        private static readonly FrameCapacities FallbackRecommended = new(1024, 768, 512, 256, 128, 16);
        private static readonly FrameCapacities FallbackAbsoluteMax = new(65536, 49152, 32768, 4096, 2048, 64);
        private static readonly FrameCapacities FallbackBytesPerElement = new(256, 1024, 1024, 16384, 4096, 2048);
        private const float FallbackMemoryBudgetRatio = 0.25f;

        // The shape families are checked too, not just Instances. They were added after the asset
        // was authored, so an existing profile deserializes them as 0 while Instances still looks
        // configured - and a zero shape capacity clamps to FrameCapacities.Min and then reallocates
        // on the very first frame that draws anything, forever. Checking only Instances would let
        // that through silently.

        private bool IsConfigured => _recommended.Instances > 0 && _bytesPerElement.Instances > 0
                                     && _recommended.ShapesOpaque > 0 && _recommended.ShapesTransparent > 0;

        public FrameCapacities Recommended =>
            IsConfigured ? FrameCapacities.Max(_recommended, FrameCapacities.Min) : FallbackRecommended;
        public FrameCapacities AbsoluteMax =>
            FrameCapacities.Max(IsConfigured ? _absoluteMax : FallbackAbsoluteMax, Recommended);
        
        public float GrowthFactor => math.max(_growthFactor, 1f);

        /// <summary>
        /// Derives the hard ceiling from the device's memory budget. The recommended configuration
        /// defines both the baseline and the proportion between families: the budget is divided by
        /// what the recommended configuration costs, and the resulting factor scales every family
        /// uniformly. So the ceiling answers "how many times bigger than the baseline does this
        /// device afford", never "let every family claim the whole budget on its own".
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
