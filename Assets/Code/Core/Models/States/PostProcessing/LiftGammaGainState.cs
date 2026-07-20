using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.Core.Models.Interfaces.PostProcessing;

namespace BH.Core.Models.States.PostProcessing
{
    [Serializable]
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct LiftGammaGainState : ILiftGammaGainState
    {
        // size = 152 bytes, elements size = 147 bytes, padding = 5 bytes
        public const int ByteSize = 152;

        public Color4State liftColor; // 48 bytes
        public Color4State gammaColor; // 48 bytes
        public Color4State gainColor; // 48 bytes
        public bool lift; // 1 byte
        public bool gamma; // 1 byte
        public bool gain; // 1 byte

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
