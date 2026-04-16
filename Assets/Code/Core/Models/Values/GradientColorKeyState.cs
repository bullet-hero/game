using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BHSDK.Models.Values;
using Core.Extensions;
using Unity.Mathematics;

namespace Core.Models.Values
{
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct GradientColorKeyState : IEquatable<GradientColorKeyState>
    {
        // size = 24 bytes, elements size = 21 bytes, padding = 3 bytes
        public const int ByteSize = 24;
        
        public float4 ColorHDR; // 16 bytes
        public float Time; // 4 bytes
        public bool Active; // 1 byte
        
        public GradientColorKeyState(GradientColorKeyValue value)
        {
            ColorHDR = value.ColorHDR.ToFloat4();
            Time = value.Time.Value;
            Active = true;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(GradientColorKeyState other)
        {
            if (!Active) return Active == other.Active;
            return Active == other.Active
                   && ColorHDR.Equals(other.ColorHDR)
                   && Time.Equals(other.Time);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override bool Equals(object obj) => obj is GradientColorKeyState other && Equals(other);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode() => HashCode.Combine(Active, ColorHDR, Time);
    }
}