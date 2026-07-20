using System.Runtime.CompilerServices;
using Unity.Mathematics;

namespace BH.GamePlayer.Models.PostProcessing
{
    public struct ShadowsMidtonesHighlightsFrameData
    {
        public bool Shadows;
        public float4 ShadowsColor;
        public bool Midtones;
        public float4 MidtonesColor;
        public bool Highlights;
        public float4 HighlightsColor;
        public float2 ShadowLimits;
        public float2 HighlightLimits;
        public bool Active;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ShadowsMidtonesHighlightsFrameData Lerp(ShadowsMidtonesHighlightsFrameData start, ShadowsMidtonesHighlightsFrameData end, float t) => new()
        {
            Shadows = start.Shadows,
            ShadowsColor = math.lerp(start.ShadowsColor, end.ShadowsColor, t),
            Midtones = start.Midtones,
            MidtonesColor = math.lerp(start.MidtonesColor, end.MidtonesColor, t),
            Highlights = start.Highlights,
            HighlightsColor = math.lerp(start.HighlightsColor, end.HighlightsColor, t),
            ShadowLimits = math.lerp(start.ShadowLimits, end.ShadowLimits, t),
            HighlightLimits = math.lerp(start.HighlightLimits, end.HighlightLimits, t),
            Active = start.Active,
        };
    }
}