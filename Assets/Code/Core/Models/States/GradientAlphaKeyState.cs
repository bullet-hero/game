using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.SDK.Models.Values;
using UnityEngine.Serialization;

namespace BH.Core.Models.States
{
    // Exempt from "let the compiler lay it out": GradientState maps four of these at hardcoded
    // FieldOffsets (4/36/68/100 for alpha, 12/44/76/108 for color, KeyStride 32), so its slots are
    // sized against this struct's exact byte count. Pack = 4 is what keeps float4 from claiming
    // 16-byte alignment under Burst and pushing a color key from 20 bytes to 32 - which would run
    // color0 straight into alpha1's slot.

    [Serializable]
    [StructLayout(LayoutKind.Sequential, Size = ByteSize, Pack = BytePack)]
    public struct GradientAlphaKeyState : IEquatable<GradientAlphaKeyState>
    {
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