using System;
using BH.SDK.Utils.Performance;
using BH.Shared.Localization;

namespace BH.Services.Shared.Performance
{
    /// <summary> The words every screen shows a performance score in. </summary>
    public static class PerformanceText
    {
        private const string Prefix = "level_performance_";

        /// <summary> The band's name. </summary>
        public static string Band(ILocalizedText text, PerformanceBand band) => band switch
        {
            PerformanceBand.Holds => text.GetOr(Prefix + "holds", "Runs smoothly"),
            PerformanceBand.Tight => text.GetOr(Prefix + "tight", "Tight"),
            PerformanceBand.DoesNotHold => text.GetOr(Prefix + "does-not-hold", "Too heavy"),
            _ => text.GetOr(Prefix + "unknown", "Not measured"),
        };

        /// <summary> Which side of the device decides the peak. </summary>
        public static string Bound(ILocalizedText text, bool gpuBound) => gpuBound
            ? text.GetOr(Prefix + "gpu-bound", "Limited by the graphics chip")
            : text.GetOr(Prefix + "cpu-bound", "Limited by the processor");

        /// <summary> One line: the band and the score, or the unknown band alone. </summary>
        public static string Describe(ILocalizedText text, ScoreResult result)
        {
            var band = Band(text, result.Band);
            if (!result.Known) return band;

            return text.Get(Prefix + "line", band, (int)Math.Round(result.Score));
        }
    }
}
