using System;
using System.Runtime.CompilerServices;
using BH.Core.Models.Interfaces.PostProcessing;

namespace BH.Core.Models.States.PostProcessing
{
    [Serializable]
    public struct AnalogGlitchState : IAnalogGlitchState
    {
        public float scanLineJitter;
        public float verticalJump;
        public float horizontalShake;
        public float colorDrift;

        public AnalogGlitchState(float scanLineJitter, float verticalJump, float horizontalShake, float colorDrift)
        {
            this.scanLineJitter = scanLineJitter;
            this.verticalJump = verticalJump;
            this.horizontalShake = horizontalShake;
            this.colorDrift = colorDrift;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetScanLineJitter() => scanLineJitter;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetVerticalJump() => verticalJump;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetHorizontalShake() => horizontalShake;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetColorDrift() => colorDrift;
    }
}
