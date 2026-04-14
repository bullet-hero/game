using System.Runtime.CompilerServices;
using BHSDK.Models.Components;
using BHSDK.Models.Values;
using Unity.Mathematics;

namespace Core.Extensions
{
    public static class LevelValuesExtensions
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 ToFloat2(this Vector2Value value) => new(value.X, value.Y);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 MinToFloat2(this Vector2Rect value) => new(value.MinX, value.MinY);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 MaxToFloat2(this Vector2Rect value) => new(value.MaxX, value.MaxY);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 MinToFloat2(this Vector2RectStep value) => new(value.MinX, value.MinY);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 MaxToFloat2(this Vector2RectStep value) => new(value.MaxX, value.MaxY);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 CenterToFloat2(this Vector2Circle value) => new(value.X, value.Y);
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 ToFloat3(this Vector3Value value) => new(value.X, value.Y, value.Z);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 MinToFloat3(this Vector3Rect value) => new(value.MinX, value.MinY, value.MinZ);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 MaxToFloat3(this Vector3Rect value) => new(value.MaxX, value.MaxY, value.MaxZ);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 MinToFloat3(this Vector3RectStep value) => new(value.MinX, value.MinY, value.MinZ);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 MaxToFloat3(this Vector3RectStep value) => new(value.MaxX, value.MaxY, value.MaxZ);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 CenterToFloat3(this Vector3Circle value) => new(value.X, value.Y, value.Z);
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 ToFloat4(this Vector4Value value) => new(value.X, value.Y, value.Z, value.W);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 MinToFloat4(this Vector4Rect value) => new(value.MinX, value.MinY, value.MinZ, value.MinW);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 MaxToFloat4(this Vector4Rect value) => new(value.MaxX, value.MaxY, value.MaxZ, value.MaxW);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 MinToFloat4(this Vector4RectStep value) => new(value.MinX, value.MinY, value.MinZ, value.MinW);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 MaxToFloat4(this Vector4RectStep value) => new(value.MaxX, value.MaxY, value.MaxZ, value.MaxW);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 CenterToFloat4(this Vector4Circle value) => new(value.X, value.Y, value.Z, value.W);
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 ToFloat4(this ColorValue value) => new(value.R, value.G, value.B, value.A);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 MinToFloat4(this ColorMinMax value) => new(value.MinR, value.MinG, value.MinB, value.MinA);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 MaxToFloat4(this ColorMinMax value) => new(value.MaxR, value.MaxG, value.MaxB, value.MaxA);
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 IntensityToFloat2(this Shake value) => new(value.IntensityX * value.Intensity, value.IntensityY * value.Intensity);
    }
}