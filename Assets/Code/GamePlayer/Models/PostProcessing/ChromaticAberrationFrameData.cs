using System.Runtime.CompilerServices;
using Unity.Mathematics;

namespace BH.GamePlayer.Models.PostProcessing
{
    public struct ChromaticAberrationFrameData
    {
        public float Intensity;
        public bool Active;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ChromaticAberrationFrameData Lerp(ChromaticAberrationFrameData start, ChromaticAberrationFrameData end, float t) => new()
        {
            Intensity = math.lerp(start.Intensity, end.Intensity, t),
            Active = start.Active,
        };
    }
}