using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.SDK.Models.Values;
using UnityEngine.Serialization;

namespace BH.Core.Models.States
{
    [Serializable]
    [StructLayout(LayoutKind.Sequential, Size = ByteSize, Pack = BytePack)]
    public struct GradientAlphaKeyState : IEquatable<GradientAlphaKeyState>
    {
        // size = 8 bytes, elements size = 8 bytes, padding = 0 bytes
        public const int ByteSize = 8;
        public const int BytePack = 4;
        
        [FormerlySerializedAs("Time")]
        public float time; // 4 bytes
        [FormerlySerializedAs("Alpha")]
        public float alpha; // 4 bytes

        public static GradientAlphaKeyState Default = new()
        {
            time = 0f,
            alpha = 1f,
        };
        
        public GradientAlphaKeyState(GradientAlphaKeyValue value)
        {
            time = value.Time;
            alpha = value.Alpha;
        }
        public GradientAlphaKeyState(float time, float alpha)
        {
            this.time = time;
            this.alpha = alpha;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(GradientAlphaKeyState other)
        {
            return time.Equals(other.time) && alpha.Equals(other.alpha);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override bool Equals(object obj) => obj is GradientAlphaKeyState other && Equals(other);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode() => HashCode.Combine(time, alpha);
    }
}