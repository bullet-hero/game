using System.Runtime.CompilerServices;
using Unity.Mathematics;

namespace BH.GamePlayer.Models.PostProcessing
{
    public struct AnalogGlitchFrameData
    {
        public float ScanLineJitter;
        public float VerticalJump;
        public float HorizontalShake;
        public float ColorDrift;
        public bool Active;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static AnalogGlitchFrameData Lerp(AnalogGlitchFrameData start, AnalogGlitchFrameData end, float t) => new()
        {
            ScanLineJitter = math.lerp(start.ScanLineJitter, end.ScanLineJitter, t),
            VerticalJump = math.lerp(start.VerticalJump, end.VerticalJump, t),
            HorizontalShake = math.lerp(start.HorizontalShake, end.HorizontalShake, t),
            ColorDrift = math.lerp(start.ColorDrift, end.ColorDrift, t),
            Active = start.Active,
        };
    }
}