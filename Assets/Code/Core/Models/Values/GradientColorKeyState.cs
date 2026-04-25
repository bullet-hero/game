using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BHSDK.Models.Values;
using Core.Extensions;
using Unity.Mathematics;

namespace Core.Models.Values
{
    [StructLayout(LayoutKind.Sequential, Size = ByteSize, Pack = BytePack)]
    public struct GradientColorKeyState : IEquatable<GradientColorKeyState>
    {
        // size = 20 bytes, elements size = 20 bytes, padding = 0 bytes
        public const int ByteSize = 20;
        public const int BytePack = 4;

        public float Time; // 4 bytes
        public float4 ColorHDR; // 16 bytes

        public GradientColorKeyState(GradientColorKeyValue value)
        {
            Time = value.Time.Value;
            ColorHDR = value.ColorHDR.ToFloat4();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(GradientColorKeyState other)
        {
            return Time.Equals(other.Time) && ColorHDR.Equals(other.ColorHDR);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override bool Equals(object obj) => obj is GradientColorKeyState other && Equals(other);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode() => HashCode.Combine(Time, ColorHDR);
    }
}