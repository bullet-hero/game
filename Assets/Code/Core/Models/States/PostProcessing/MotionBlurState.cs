using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.Core.Models.Interfaces.PostProcessing;

namespace BH.Core.Models.States.PostProcessing
{
    [Serializable]
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct MotionBlurState : IMotionBlurState
    {
        // size = 8 bytes, elements size = 4 bytes, padding = 4 bytes
        public const int ByteSize = 8;

        public float intensity; // 4 bytes

        public MotionBlurState(float intensity)
        {
            this.intensity = intensity;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetIntensity() => intensity;
    }
}
