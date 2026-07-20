using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.Core.Models.Interfaces.PostProcessing;

namespace BH.Core.Models.States.PostProcessing
{
    [Serializable]
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct LensDistortionState : ILensDistortionState
    {
        // size = 56 bytes, elements size = 56 bytes, padding = 0 bytes
        public const int ByteSize = 56;

        public Vector2State multiplier; // 24 bytes
        public Vector2State center; // 24 bytes
        public float intensity; // 4 bytes
        public float scale; // 4 bytes

        public LensDistortionState(Vector2State multiplier, Vector2State center, float intensity, float scale)
        {
            this.multiplier = multiplier;
            this.center = center;
            this.intensity = intensity;
            this.scale = scale;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Vector2State GetMultiplier() => multiplier;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Vector2State GetCenter() => center;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetIntensity() => intensity;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetScale() => scale;
    }
}
