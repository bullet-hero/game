namespace BH.Core.Models
{
    /// <summary>
    /// The eight curves of a ColorCurves keyframe, as an index rather than eight names - which is
    /// what lets everything downstream (the side table, the blend, the provider, the inspector's
    /// rows) be one loop instead of eight copies of the same line. The order is the order URP's own
    /// component declares them in, and <see cref="ColorCurveChannels.Count"/> is what closes it.
    /// </summary>
    public enum ColorCurveChannel : byte
    {
        Master = 0,
        Red = 1,
        Green = 2,
        Blue = 3,
        HueVsHue = 4,
        HueVsSat = 5,
        SatVsSat = 6,
        LumVsSat = 7,
    }

    public static class ColorCurveChannels
    {
        /// <summary> How many channels there are - the length of every per-channel array here. </summary>
        public const int Count = 8;

        /// <summary> Whether this channel is an absolute mapping (Master/Red/Green/Blue), whose
        /// neutral is the identity line, rather than an offset or multiplier whose neutral is a flat
        /// PostProcessingRules.ColorCurves.CurveNeutral. The one distinction the whole neutral
        /// handling turns on. </summary>
        public static bool IsMapping(ColorCurveChannel channel) => channel <= ColorCurveChannel.Blue;
    }
}
