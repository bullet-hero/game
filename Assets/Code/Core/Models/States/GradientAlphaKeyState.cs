using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.SDK.Models.Values;

namespace BH.Core.Models.States
{
    [StructLayout(LayoutKind.Sequential, Size = ByteSize, Pack = BytePack)]
    public struct GradientAlphaKeyState : IEquatable<GradientAlphaKeyState>
    {
        // size = 8 bytes, elements size = 8 bytes, padding = 0 bytes
        public const int ByteSize = 8;
        public const int BytePack = 4;
        
        public float Time; // 4 bytes
        public float Alpha; // 4 bytes
        
        public GradientAlphaKeyState(GradientAlphaKeyValue value)
        {
            Time = value.Time;
            Alpha = value.Alpha;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(GradientAlphaKeyState other)
        {
            return Time.Equals(other.Time) && Alpha.Equals(other.Alpha);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override bool Equals(object obj) => obj is GradientAlphaKeyState other && Equals(other);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode() => HashCode.Combine(Time, Alpha);
    }
}