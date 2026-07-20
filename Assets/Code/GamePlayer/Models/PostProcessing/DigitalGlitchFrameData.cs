using System.Runtime.CompilerServices;
using Unity.Mathematics;

namespace BH.GamePlayer.Models.PostProcessing
{
    public struct DigitalGlitchFrameData
    {
        public float Intensity;
        public bool Active;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static DigitalGlitchFrameData Lerp(DigitalGlitchFrameData start, DigitalGlitchFrameData end, float t) => new()
        {
            Intensity = math.lerp(start.Intensity, end.Intensity, t),
            Active = start.Active,
        };
    }
}