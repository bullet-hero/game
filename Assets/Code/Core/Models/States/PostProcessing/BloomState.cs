using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.Core.Models.Interfaces.PostProcessing;

namespace BH.Core.Models.States.PostProcessing
{
    [Serializable]
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct BloomState : IBloomState
    {
        // size = 56 bytes, elements size = 56 bytes, padding = 0 bytes
        public const int ByteSize = 56;

        public Color4State color; // 48 bytes
        public float intensity; // 4 bytes
        public float scatter; // 4 bytes

        public BloomState(Color4State color, float intensity, float scatter)
        {
            this.color = color;
            this.intensity = intensity;
            this.scatter = scatter;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Color4State GetColor() => color;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetIntensity() => intensity;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetScatter() => scatter;
    }
}
