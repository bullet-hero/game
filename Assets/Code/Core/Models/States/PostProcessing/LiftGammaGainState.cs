using System;
using System.Runtime.CompilerServices;
using BH.Core.Models.Interfaces.PostProcessing;

namespace BH.Core.Models.States.PostProcessing
{
    [Serializable]
    public struct LiftGammaGainState : ILiftGammaGainState
    {
        public Color3State liftColor;
        public Color3State gammaColor;
        public Color3State gainColor;
        public bool lift;
        public bool gamma;
        public bool gain;

        public LiftGammaGainState(bool lift, Color3State liftColor,
            bool gamma, Color3State gammaColor, bool gain, Color3State gainColor)
        {
            this.lift = lift;
            this.liftColor = liftColor;
            this.gamma = gamma;
            this.gammaColor = gammaColor;
            this.gain = gain;
            this.gainColor = gainColor;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool GetLift() => lift;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Color3State GetLiftColor() => liftColor;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool GetGamma() => gamma;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Color3State GetGammaColor() => gammaColor;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool GetGain() => gain;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Color3State GetGainColor() => gainColor;
    }
}
