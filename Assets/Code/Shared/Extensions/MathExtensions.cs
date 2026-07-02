using System.Runtime.CompilerServices;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Shared.Extensions
{
    public static class MathExtensions
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 ToFloat2(this Vector2 value) => new(value.x, value.y);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 ToFloat2(this Vector3 value) => new(value.x, value.y);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 ToFloat2(this Vector4 value) => new(value.x, value.y);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2 ToVector2(this float2 value) => new(value.x, value.y);
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 ToFloat3(this Vector3 value) => new(value.x, value.y, value.z);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 ToFloat3(this Vector4 value) => new(value.x, value.y, value.z);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3 ToVector3(this float2 value) => new(value.x, value.y);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3 ToVector3(this float3 value) => new(value.x, value.y, value.z);
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 ToFloat4(this Vector4 value) => new(value.x, value.y, value.z, value.w);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector4 ToVector4(this float2 value) => new(value.x, value.y);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector4 ToVector4(this float3 value) => new(value.x, value.y, value.z);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector4 ToVector4(this float4 value) => new(value.x, value.y, value.z, value.w);
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Color ToColor(this float4 value) => new(value.x, value.y, value.z, value.w);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 ToFloat4(this Color color) => new(color.r, color.g, color.b, color.a);
    }
}