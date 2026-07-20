using System.Runtime.CompilerServices;
using Unity.Mathematics;

namespace BH.GamePlayer.Models.PostProcessing
{
    public struct ColorCurvesFrameData
    {
        public float HueVsHue;
        public float SatVsSat;
        public bool Active;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ColorCurvesFrameData Lerp(ColorCurvesFrameData start, ColorCurvesFrameData end, float t) => new()
        {
            HueVsHue = math.lerp(start.HueVsHue, end.HueVsHue, t),
            SatVsSat = math.lerp(start.SatVsSat, end.SatVsSat, t),
            Active = start.Active,
        };
    }
}