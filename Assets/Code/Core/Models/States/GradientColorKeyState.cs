using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.Core.Extensions;
using BH.SDK.Models.Values;
using BH.Shared;
using Unity.Mathematics;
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
    public struct GradientColorKeyState : IEquatable<GradientColorKeyState>
    {
        public const int ByteSize = 20;
        public const int BytePack = 4;

        [FormerlySerializedAs("Time")]
        public float time; // 4 bytes
        [FormerlySerializedAs("ColorHDR")]
        public float4 colorHDR; // 16 bytes

        public static GradientColorKeyState Default = new()
        {
            time = 0f,
            colorHDR = color.white,
        };
        
        public GradientColorKeyState(GradientColorKeyValue value)
        {
            time = value.Time;
            colorHDR = value.Color4.ToFloat4();
        }
        public GradientColorKeyState(float time, float4 colorHDR)
        {
            this.time = time;
            this.colorHDR = colorHDR;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(GradientColorKeyState other)
        {
            return time.Equals(other.time) && colorHDR.Equals(other.colorHDR);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override bool Equals(object obj) => obj is GradientColorKeyState other && Equals(other);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode() => HashCode.Combine(time, colorHDR);
    }
}