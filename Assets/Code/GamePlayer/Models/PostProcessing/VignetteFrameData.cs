using System.Runtime.CompilerServices;
using Unity.Mathematics;

namespace BH.GamePlayer.Models.PostProcessing
{
    public struct VignetteFrameData
    {
        public float4 Color;
        public float2 Center;
        public float Intensity;
        public float Smoothness;
        public bool Rounded;
        public bool Active;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static VignetteFrameData Lerp(VignetteFrameData start, VignetteFrameData end, float t) => new()
        {
            Color = math.lerp(start.Color, end.Color, t),
            Center = math.lerp(start.Center, end.Center, t),
            Intensity = math.lerp(start.Intensity, end.Intensity, t),
            Smoothness = math.lerp(start.Smoothness, end.Smoothness, t),
            Rounded = start.Rounded,
            Active = start.Active,
        };
    }
}