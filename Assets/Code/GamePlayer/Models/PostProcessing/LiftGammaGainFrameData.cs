using System.Runtime.CompilerServices;
using Unity.Mathematics;

namespace BH.GamePlayer.Models.PostProcessing
{
    public struct LiftGammaGainFrameData
    {
        public bool Lift;
        public float4 LiftColor;
        public bool Gamma;
        public float4 GammaColor;
        public bool Gain;
        public float4 GainColor;
        public bool Active;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static LiftGammaGainFrameData Lerp(LiftGammaGainFrameData start, LiftGammaGainFrameData end, float t) => new()
        {
            Lift = start.Lift,
            LiftColor = math.lerp(start.LiftColor, end.LiftColor, t),
            Gamma = start.Gamma,
            GammaColor = math.lerp(start.GammaColor, end.GammaColor, t),
            Gain = start.Gain,
            GainColor = math.lerp(start.GainColor, end.GainColor, t),
            Active = start.Active,
        };
    }
}