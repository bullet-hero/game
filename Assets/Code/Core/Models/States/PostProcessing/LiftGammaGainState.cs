using System;
using System.Runtime.CompilerServices;
using BH.Core.Models.Interfaces.PostProcessing;

namespace BH.Core.Models.States.PostProcessing
{
    [Serializable]
    public struct LiftGammaGainState : ILiftGammaGainState
    {
        public Color4State liftColor;
        public Color4State gammaColor;
        public Color4State gainColor;
        public bool lift;
        public bool gamma;
        public bool gain;

        public LiftGammaGainState(bool lift, Color4State liftColor,
            bool gamma, Color4State gammaColor, bool gain, Color4State gainColor)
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
        public Color4State GetLiftColor() => liftColor;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool GetGamma() => gamma;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Color4State GetGammaColor() => gammaColor;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool GetGain() => gain;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Color4State GetGainColor() => gainColor;
    }
}
