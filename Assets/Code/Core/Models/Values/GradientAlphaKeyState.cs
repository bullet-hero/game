using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BHSDK.Models.Values;

namespace Core.Models.Values
{
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct GradientAlphaKeyState : IEquatable<GradientAlphaKeyState>
    {
        // size = 16 bytes, elements size = 9 bytes, padding = 7 bytes
        public const int ByteSize = 16;
        
        public float Alpha; // 4 bytes
        public float Time; // 4 bytes
        public bool Active; // 1 byte
        
        public GradientAlphaKeyState(GradientAlphaKeyValue value)
        {
            Alpha = value.Alpha.Value;
            Time = value.Time.Value;
            Active = true;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(GradientAlphaKeyState other)
        {
            if (!Active) return Active == other.Active;
            return Active == other.Active
                   && Alpha.Equals(other.Alpha)
                   && Time.Equals(other.Time);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override bool Equals(object obj) => obj is GradientAlphaKeyState other && Equals(other);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode() => HashCode.Combine(Active, Alpha, Time);
    }
}