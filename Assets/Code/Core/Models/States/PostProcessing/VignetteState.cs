using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.Core.Models.Interfaces.PostProcessing;

namespace BH.Core.Models.States.PostProcessing
{
    [Serializable]
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct VignetteState : IVignetteState
    {
        // size = 88 bytes, elements size = 81 bytes, padding = 7 bytes
        public const int ByteSize = 88;

        public Color4State color; // 48 bytes
        public Vector2State center; // 24 bytes
        public float intensity; // 4 bytes
        public float smoothness; // 4 bytes
        public bool rounded; // 1 byte

        public VignetteState(Color4State color, Vector2State center, float intensity, float smoothness, bool rounded)
        {
            this.color = color;
            this.center = center;
            this.intensity = intensity;
            this.smoothness = smoothness;
            this.rounded = rounded;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Color4State GetColor() => color;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Vector2State GetCenter() => center;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetIntensity() => intensity;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetSmoothness() => smoothness;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool GetRounded() => rounded;
    }
}
