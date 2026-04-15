using System.Runtime.CompilerServices;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Shared.Extensions
{
    public static class ColorExtensions
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Color ToColor(this float4 value) => new(value.x, value.y, value.z, value.w);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 ToFloat4(this Color color) => new(color.r, color.g, color.b, color.a);
    }
}