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
    [Serializable]
    [StructLayout(LayoutKind.Sequential, Size = ByteSize, Pack = BytePack)]
    public struct GradientColorKeyState : IEquatable<GradientColorKeyState>
    {
        // size = 20 bytes, elements size = 20 bytes, padding = 0 bytes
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
            colorHDR = value.ColorHDR.ToFloat4();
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