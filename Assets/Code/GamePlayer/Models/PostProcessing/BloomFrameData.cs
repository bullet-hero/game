using System.Runtime.CompilerServices;
using Unity.Mathematics;

namespace BH.GamePlayer.Models.PostProcessing
{
    /// <summary> Ready-to-apply resolved values for one PostProcessing effect - the "answer" PostProcessingMath
    /// hands back and PostProcessingProvider pushes straight into a VolumeComponent, no further computation
    /// needed. Bool/enum fields are never blended between two keyframes (matches FrameMath.GetBool's "Floor"
    /// convention) - lerp always keeps the start (lower bound) value for them. </summary>
    public struct BloomFrameData
    {
        public float4 Color;
        public float Intensity;
        public float Scatter;
        public bool Active;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static BloomFrameData Lerp(BloomFrameData start, BloomFrameData end, float t) => new()
        {
            Color = math.lerp(start.Color, end.Color, t),
            Intensity = math.lerp(start.Intensity, end.Intensity, t),
            Scatter = math.lerp(start.Scatter, end.Scatter, t),
            Active = start.Active,
        };
    }
}