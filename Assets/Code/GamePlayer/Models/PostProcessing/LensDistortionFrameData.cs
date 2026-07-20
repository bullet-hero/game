using System.Runtime.CompilerServices;
using Unity.Mathematics;

namespace BH.GamePlayer.Models.PostProcessing
{
    public struct LensDistortionFrameData
    {
        public float2 Multiplier;
        public float2 Center;
        public float Intensity;
        public float Scale;
        public bool Active;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static LensDistortionFrameData Lerp(LensDistortionFrameData start, LensDistortionFrameData end, float t) => new()
        {
            Multiplier = math.lerp(start.Multiplier, end.Multiplier, t),
            Center = math.lerp(start.Center, end.Center, t),
            Intensity = math.lerp(start.Intensity, end.Intensity, t),
            Scale = math.lerp(start.Scale, end.Scale, t),
            Active = start.Active,
        };
    }
}