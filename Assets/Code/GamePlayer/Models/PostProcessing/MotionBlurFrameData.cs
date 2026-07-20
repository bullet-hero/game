using System.Runtime.CompilerServices;
using Unity.Mathematics;

namespace BH.GamePlayer.Models.PostProcessing
{
    public struct MotionBlurFrameData
    {
        public float Intensity;
        public bool Active;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static MotionBlurFrameData Lerp(MotionBlurFrameData start, MotionBlurFrameData end, float t) => new()
        {
            Intensity = math.lerp(start.Intensity, end.Intensity, t),
            Active = start.Active,
        };
    }
}