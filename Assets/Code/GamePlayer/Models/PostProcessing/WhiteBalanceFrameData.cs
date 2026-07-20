using System.Runtime.CompilerServices;
using Unity.Mathematics;

namespace BH.GamePlayer.Models.PostProcessing
{
    public struct WhiteBalanceFrameData
    {
        public float Temperature;
        public float Tint;
        public bool Active;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static WhiteBalanceFrameData Lerp(WhiteBalanceFrameData start, WhiteBalanceFrameData end, float t) => new()
        {
            Temperature = math.lerp(start.Temperature, end.Temperature, t),
            Tint = math.lerp(start.Tint, end.Tint, t),
            Active = start.Active,
        };
    }
}