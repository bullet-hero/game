using System;
using BH.SDK.Utils.Performance;
using BH.Services.Shared.Elements;
using BH.Shared.Localization;

namespace BH.Services.Shared.Performance
{
    /// <summary> The words and the gauge every screen shows a performance score in. </summary>
    public static class PerformanceText
    {
        private const string Prefix = "level_performance_";

        /// <summary> The colour classes of <see cref="GaugeBars"/>, one per band (Style.uss, "gauge-bars").
        /// </summary>
        public const string GaugePrefix = "gauge-bars--";

        /// <summary> The band's name. </summary>
        public static string Band(ILocalizedText text, PerformanceBand band) => band switch
        {
            PerformanceBand.Holds => text.GetOr(Prefix + "holds", "Runs smoothly"),
            PerformanceBand.Tight => text.GetOr(Prefix + "tight", "Tight"),
            PerformanceBand.Drops => text.GetOr(Prefix + "drops", "Frame drops"),
            PerformanceBand.SevereDrops => text.GetOr(Prefix + "severe-drops", "Severe frame drops"),
            PerformanceBand.DoesNotHold => text.GetOr(Prefix + "does-not-hold", "Too heavy"),
            _ => text.GetOr(Prefix + "unknown", "Not measured"),
        };

        /// <summary> How many of the gauge's five bars a band lights: five for the lightest, none unknown.
        /// </summary>
        public static int Lit(PerformanceBand band)
            => band == PerformanceBand.Unknown ? 0 : (int)PerformanceBand.DoesNotHold + 1 - (int)band;

        /// <summary> The band's colour class on a <see cref="GaugeBars"/>; null for unknown. </summary>
        public static string GaugeClass(PerformanceBand band) => band switch
        {
            PerformanceBand.Holds => GaugePrefix + "holds",
            PerformanceBand.Tight => GaugePrefix + "tight",
            PerformanceBand.Drops => GaugePrefix + "drops",
            PerformanceBand.SevereDrops => GaugePrefix + "severe-drops",
            PerformanceBand.DoesNotHold => GaugePrefix + "does-not-hold",
            _ => null,
        };

        /// <summary> Shows <paramref name="band"/> on <paramref name="gauge"/>. </summary>
        public static void Show(GaugeBars gauge, PerformanceBand band) => gauge?.Set(Lit(band), GaugeClass(band));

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