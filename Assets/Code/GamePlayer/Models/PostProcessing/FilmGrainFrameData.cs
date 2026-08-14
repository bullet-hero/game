using System.Runtime.CompilerServices;
using BH.SDK.Models.Enums;
using Unity.Mathematics;

namespace BH.GamePlayer.Models.PostProcessing
{
    public struct FilmGrainFrameData
    {
        public FilmGrainType Type;
        public float Intensity;
        public bool Active;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FilmGrainFrameData Lerp(FilmGrainFrameData start, FilmGrainFrameData end, float t) => new()
        {
            Type = start.Type,
            Intensity = math.lerp(start.Intensity, end.Intensity, t),
            Active = start.Active,
        };
    }
}