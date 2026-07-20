using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.Core.Models.Interfaces.PostProcessing;

namespace BH.Core.Models.States.PostProcessing
{
    [Serializable]
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct AnalogGlitchState : IAnalogGlitchState
    {
        // size = 16 bytes, elements size = 16 bytes, padding = 0 bytes
        public const int ByteSize = 16;

        public float scanLineJitter; // 4 bytes
        public float verticalJump; // 4 bytes
        public float horizontalShake; // 4 bytes
        public float colorDrift; // 4 bytes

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
