using System.Runtime.CompilerServices;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Shared.Extensions
{
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public static class MathExtensions
    {
        // int2, int3, int4
        // Vector2Int, Vector3Int
        // long2, long3, long4
        // uint2, uint3, uint4
        // ulong2, ulong3, ulong4
        // float2, float3, float4
        // Vector2, Vector3, Vector4
        // double2, double3, double4
        // Color

        // ----------------------------------------------------------------------------------------------

        #region int2

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int2 ToInt2(this int2 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int2 ToInt2(this int3 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int2 ToInt2(this int4 value) => new(value.x, value.y);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int2 ToInt2(this Vector2Int value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int2 ToInt2(this Vector3Int value) => new(value.x, value.y);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int2 ToInt2(this uint2 value) => new((int)value.x, (int)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int2 ToInt2(this uint3 value) => new((int)value.x, (int)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int2 ToInt2(this uint4 value) => new((int)value.x, (int)value.y);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int2 ToInt2(this float2 value) => new((int)value.x, (int)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int2 ToInt2(this float3 value) => new((int)value.x, (int)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int2 ToInt2(this float4 value) => new((int)value.x, (int)value.y);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int2 ToInt2(this Vector2 value) => new((int)value.x, (int)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int2 ToInt2(this Vector3 value) => new((int)value.x, (int)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int2 ToInt2(this Vector4 value) => new((int)value.x, (int)value.y);

        // ----- long / ulong / double -----
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int2 ToInt2(this long2 value) => new((int)value.x, (int)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int2 ToInt2(this long3 value) => new((int)value.x, (int)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int2 ToInt2(this long4 value) => new((int)value.x, (int)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int2 ToInt2(this ulong2 value) => new((int)value.x, (int)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int2 ToInt2(this ulong3 value) => new((int)value.x, (int)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int2 ToInt2(this ulong4 value) => new((int)value.x, (int)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int2 ToInt2(this double2 value) => new((int)value.x, (int)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int2 ToInt2(this double3 value) => new((int)value.x, (int)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int2 ToInt2(this double4 value) => new((int)value.x, (int)value.y);

        #endregion

        #region int3

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int3 ToInt3(this int2 value) => new(value.x, value.y, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int3 ToInt3(this int3 value) => new(value.x, value.y, value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int3 ToInt3(this int4 value) => new(value.x, value.y, value.z);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int3 ToInt3(this Vector2Int value) => new(value.x, value.y, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int3 ToInt3(this Vector3Int value) => new(value.x, value.y, value.z);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int3 ToInt3(this uint2 value) => new((int)value.x, (int)value.y, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int3 ToInt3(this uint3 value) => new((int)value.x, (int)value.y, (int)value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int3 ToInt3(this uint4 value) => new((int)value.x, (int)value.y, (int)value.z);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int3 ToInt3(this float2 value) => new((int)value.x, (int)value.y, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int3 ToInt3(this float3 value) => new((int)value.x, (int)value.y, (int)value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int3 ToInt3(this float4 value) => new((int)value.x, (int)value.y, (int)value.z);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int3 ToInt3(this Vector2 value) => new((int)value.x, (int)value.y, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int3 ToInt3(this Vector3 value) => new((int)value.x, (int)value.y, (int)value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int3 ToInt3(this Vector4 value) => new((int)value.x, (int)value.y, (int)value.z);

        // ----- long / ulong / double -----
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int3 ToInt3(this long2 value) => new((int)value.x, (int)value.y, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int3 ToInt3(this long3 value) => new((int)value.x, (int)value.y, (int)value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int3 ToInt3(this long4 value) => new((int)value.x, (int)value.y, (int)value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int3 ToInt3(this ulong2 value) => new((int)value.x, (int)value.y, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int3 ToInt3(this ulong3 value) => new((int)value.x, (int)value.y, (int)value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int3 ToInt3(this ulong4 value) => new((int)value.x, (int)value.y, (int)value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int3 ToInt3(this double2 value) => new((int)value.x, (int)value.y, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int3 ToInt3(this double3 value) => new((int)value.x, (int)value.y, (int)value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int3 ToInt3(this double4 value) => new((int)value.x, (int)value.y, (int)value.z);

        #endregion

        #region int4

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int4 ToInt4(this int2 value) => new(value.x, value.y, 0, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int4 ToInt4(this int3 value) => new(value.x, value.y, value.z, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int4 ToInt4(this int4 value) => new(value.x, value.y, value.z, value.w);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int4 ToInt4(this Vector2Int value) => new(value.x, value.y, 0, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int4 ToInt4(this Vector3Int value) => new(value.x, value.y, value.z, 0);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int4 ToInt4(this uint2 value) => new((int)value.x, (int)value.y, 0, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int4 ToInt4(this uint3 value) => new((int)value.x, (int)value.y, (int)value.z, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int4 ToInt4(this uint4 value) => new((int)value.x, (int)value.y, (int)value.z, (int)value.w);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int4 ToInt4(this float2 value) => new((int)value.x, (int)value.y, 0, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int4 ToInt4(this float3 value) => new((int)value.x, (int)value.y, (int)value.z, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int4 ToInt4(this float4 value) => new((int)value.x, (int)value.y, (int)value.z, (int)value.w);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int4 ToInt4(this Vector2 value) => new((int)value.x, (int)value.y, 0, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int4 ToInt4(this Vector3 value) => new((int)value.x, (int)value.y, (int)value.z, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int4 ToInt4(this Vector4 value) => new((int)value.x, (int)value.y, (int)value.z, (int)value.w);

        // ----- long / ulong / double -----
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int4 ToInt4(this long2 value) => new((int)value.x, (int)value.y, 0, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int4 ToInt4(this long3 value) => new((int)value.x, (int)value.y, (int)value.z, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int4 ToInt4(this long4 value) => new((int)value.x, (int)value.y, (int)value.z, (int)value.w);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int4 ToInt4(this ulong2 value) => new((int)value.x, (int)value.y, 0, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int4 ToInt4(this ulong3 value) => new((int)value.x, (int)value.y, (int)value.z, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int4 ToInt4(this ulong4 value) => new((int)value.x, (int)value.y, (int)value.z, (int)value.w);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int4 ToInt4(this double2 value) => new((int)value.x, (int)value.y, 0, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int4 ToInt4(this double3 value) => new((int)value.x, (int)value.y, (int)value.z, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int4 ToInt4(this double4 value) => new((int)value.x, (int)value.y, (int)value.z, (int)value.w);

        #endregion

        
        #region uint2

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint2 ToUInt2(this int2 value) => new((uint)value.x, (uint)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint2 ToUInt2(this int3 value) => new((uint)value.x, (uint)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint2 ToUInt2(this int4 value) => new((uint)value.x, (uint)value.y);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint2 ToUInt2(this Vector2Int value) => new((uint)value.x, (uint)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint2 ToUInt2(this Vector3Int value) => new((uint)value.x, (uint)value.y);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint2 ToUInt2(this uint2 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint2 ToUInt2(this uint3 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint2 ToUInt2(this uint4 value) => new(value.x, value.y);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint2 ToUInt2(this float2 value) => new((uint)value.x, (uint)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint2 ToUInt2(this float3 value) => new((uint)value.x, (uint)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint2 ToUInt2(this float4 value) => new((uint)value.x, (uint)value.y);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint2 ToUInt2(this Vector2 value) => new((uint)value.x, (uint)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint2 ToUInt2(this Vector3 value) => new((uint)value.x, (uint)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint2 ToUInt2(this Vector4 value) => new((uint)value.x, (uint)value.y);

        // ----- long / ulong / double -----
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint2 ToUInt2(this long2 value) => new((uint)value.x, (uint)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint2 ToUInt2(this long3 value) => new((uint)value.x, (uint)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint2 ToUInt2(this long4 value) => new((uint)value.x, (uint)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint2 ToUInt2(this ulong2 value) => new((uint)value.x, (uint)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint2 ToUInt2(this ulong3 value) => new((uint)value.x, (uint)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint2 ToUInt2(this ulong4 value) => new((uint)value.x, (uint)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint2 ToUInt2(this double2 value) => new((uint)value.x, (uint)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint2 ToUInt2(this double3 value) => new((uint)value.x, (uint)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint2 ToUInt2(this double4 value) => new((uint)value.x, (uint)value.y);

        #endregion

        #region uint3

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint3 ToUInt3(this int2 value) => new((uint)value.x, (uint)value.y, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint3 ToUInt3(this int3 value) => new((uint)value.x, (uint)value.y, (uint)value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint3 ToUInt3(this int4 value) => new((uint)value.x, (uint)value.y, (uint)value.z);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint3 ToUInt3(this Vector2Int value) => new((uint)value.x, (uint)value.y, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint3 ToUInt3(this Vector3Int value) => new((uint)value.x, (uint)value.y, (uint)value.z);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint3 ToUInt3(this uint2 value) => new(value.x, value.y, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint3 ToUInt3(this uint3 value) => new(value.x, value.y, value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint3 ToUInt3(this uint4 value) => new(value.x, value.y, value.z);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint3 ToUInt3(this float2 value) => new((uint)value.x, (uint)value.y, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint3 ToUInt3(this float3 value) => new((uint)value.x, (uint)value.y, (uint)value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint3 ToUInt3(this float4 value) => new((uint)value.x, (uint)value.y, (uint)value.z);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint3 ToUInt3(this Vector2 value) => new((uint)value.x, (uint)value.y, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint3 ToUInt3(this Vector3 value) => new((uint)value.x, (uint)value.y, (uint)value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint3 ToUInt3(this Vector4 value) => new((uint)value.x, (uint)value.y, (uint)value.z);

        // ----- long / ulong / double -----
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint3 ToUInt3(this long2 value) => new((uint)value.x, (uint)value.y, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint3 ToUInt3(this long3 value) => new((uint)value.x, (uint)value.y, (uint)value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint3 ToUInt3(this long4 value) => new((uint)value.x, (uint)value.y, (uint)value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint3 ToUInt3(this ulong2 value) => new((uint)value.x, (uint)value.y, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint3 ToUInt3(this ulong3 value) => new((uint)value.x, (uint)value.y, (uint)value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint3 ToUInt3(this ulong4 value) => new((uint)value.x, (uint)value.y, (uint)value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint3 ToUInt3(this double2 value) => new((uint)value.x, (uint)value.y, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint3 ToUInt3(this double3 value) => new((uint)value.x, (uint)value.y, (uint)value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint3 ToUInt3(this double4 value) => new((uint)value.x, (uint)value.y, (uint)value.z);

        #endregion

        #region uint4

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint4 ToUInt4(this int2 value) => new((uint)value.x, (uint)value.y, 0, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint4 ToUInt4(this int3 value) => new((uint)value.x, (uint)value.y, (uint)value.z, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint4 ToUInt4(this int4 value) => new((uint)value.x, (uint)value.y, (uint)value.z, (uint)value.w);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint4 ToUInt4(this Vector2Int value) => new((uint)value.x, (uint)value.y, 0, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint4 ToUInt4(this Vector3Int value) => new((uint)value.x, (uint)value.y, (uint)value.z, 0);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint4 ToUInt4(this uint2 value) => new(value.x, value.y, 0, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint4 ToUInt4(this uint3 value) => new(value.x, value.y, value.z, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint4 ToUInt4(this uint4 value) => new(value.x, value.y, value.z, value.w);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint4 ToUInt4(this float2 value) => new((uint)value.x, (uint)value.y, 0, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint4 ToUInt4(this float3 value) => new((uint)value.x, (uint)value.y, (uint)value.z, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint4 ToUInt4(this float4 value) => new((uint)value.x, (uint)value.y, (uint)value.z, (uint)value.w);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint4 ToUInt4(this Vector2 value) => new((uint)value.x, (uint)value.y, 0, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint4 ToUInt4(this Vector3 value) => new((uint)value.x, (uint)value.y, (uint)value.z, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint4 ToUInt4(this Vector4 value) => new((uint)value.x, (uint)value.y, (uint)value.z, (uint)value.w);

        // ----- long / ulong / double -----
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint4 ToUInt4(this long2 value) => new((uint)value.x, (uint)value.y, 0, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint4 ToUInt4(this long3 value) => new((uint)value.x, (uint)value.y, (uint)value.z, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint4 ToUInt4(this long4 value) => new((uint)value.x, (uint)value.y, (uint)value.z, (uint)value.w);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint4 ToUInt4(this ulong2 value) => new((uint)value.x, (uint)value.y, 0, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint4 ToUInt4(this ulong3 value) => new((uint)value.x, (uint)value.y, (uint)value.z, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint4 ToUInt4(this ulong4 value) => new((uint)value.x, (uint)value.y, (uint)value.z, (uint)value.w);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint4 ToUInt4(this double2 value) => new((uint)value.x, (uint)value.y, 0, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint4 ToUInt4(this double3 value) => new((uint)value.x, (uint)value.y, (uint)value.z, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint4 ToUInt4(this double4 value) => new((uint)value.x, (uint)value.y, (uint)value.z, (uint)value.w);

        #endregion

        
        #region Vector2Int

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2Int ToVector2Int(this int2 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2Int ToVector2Int(this int3 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2Int ToVector2Int(this int4 value) => new(value.x, value.y);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2Int ToVector2Int(this Vector2Int value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2Int ToVector2Int(this Vector3Int value) => new(value.x, value.y);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2Int ToVector2Int(this uint2 value) => new((int)value.x, (int)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2Int ToVector2Int(this uint3 value) => new((int)value.x, (int)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2Int ToVector2Int(this uint4 value) => new((int)value.x, (int)value.y);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2Int ToVector2Int(this float2 value) => new((int)value.x, (int)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2Int ToVector2Int(this float3 value) => new((int)value.x, (int)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2Int ToVector2Int(this float4 value) => new((int)value.x, (int)value.y);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2Int ToVector2Int(this Vector2 value) => new((int)value.x, (int)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2Int ToVector2Int(this Vector3 value) => new((int)value.x, (int)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2Int ToVector2Int(this Vector4 value) => new((int)value.x, (int)value.y);

        // ----- long / ulong / double -----
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2Int ToVector2Int(this long2 value) => new((int)value.x, (int)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2Int ToVector2Int(this long3 value) => new((int)value.x, (int)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2Int ToVector2Int(this long4 value) => new((int)value.x, (int)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2Int ToVector2Int(this ulong2 value) => new((int)value.x, (int)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2Int ToVector2Int(this ulong3 value) => new((int)value.x, (int)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2Int ToVector2Int(this ulong4 value) => new((int)value.x, (int)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2Int ToVector2Int(this double2 value) => new((int)value.x, (int)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2Int ToVector2Int(this double3 value) => new((int)value.x, (int)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2Int ToVector2Int(this double4 value) => new((int)value.x, (int)value.y);

        #endregion

        #region Vector3Int

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3Int ToVector3Int(this int2 value) => new(value.x, value.y, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3Int ToVector3Int(this int3 value) => new(value.x, value.y, value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3Int ToVector3Int(this int4 value) => new(value.x, value.y, value.z);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3Int ToVector3Int(this Vector2Int value) => new(value.x, value.y, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3Int ToVector3Int(this Vector3Int value) => new(value.x, value.y, value.z);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3Int ToVector3Int(this uint2 value) => new((int)value.x, (int)value.y, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3Int ToVector3Int(this uint3 value) => new((int)value.x, (int)value.y, (int)value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3Int ToVector3Int(this uint4 value) => new((int)value.x, (int)value.y, (int)value.z);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3Int ToVector3Int(this float2 value) => new((int)value.x, (int)value.y, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3Int ToVector3Int(this float3 value) => new((int)value.x, (int)value.y, (int)value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3Int ToVector3Int(this float4 value) => new((int)value.x, (int)value.y, (int)value.z);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3Int ToVector3Int(this Vector2 value) => new((int)value.x, (int)value.y, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3Int ToVector3Int(this Vector3 value) => new((int)value.x, (int)value.y, (int)value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3Int ToVector3Int(this Vector4 value) => new((int)value.x, (int)value.y, (int)value.z);

        // ----- long / ulong / double -----
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3Int ToVector3Int(this long2 value) => new((int)value.x, (int)value.y, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3Int ToVector3Int(this long3 value) => new((int)value.x, (int)value.y, (int)value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3Int ToVector3Int(this long4 value) => new((int)value.x, (int)value.y, (int)value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3Int ToVector3Int(this ulong2 value) => new((int)value.x, (int)value.y, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3Int ToVector3Int(this ulong3 value) => new((int)value.x, (int)value.y, (int)value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3Int ToVector3Int(this ulong4 value) => new((int)value.x, (int)value.y, (int)value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3Int ToVector3Int(this double2 value) => new((int)value.x, (int)value.y, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3Int ToVector3Int(this double3 value) => new((int)value.x, (int)value.y, (int)value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3Int ToVector3Int(this double4 value) => new((int)value.x, (int)value.y, (int)value.z);

        #endregion

        
        #region float2

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 ToFloat2(this int2 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 ToFloat2(this int3 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 ToFloat2(this int4 value) => new(value.x, value.y);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 ToFloat2(this Vector2Int value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 ToFloat2(this Vector3Int value) => new(value.x, value.y);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 ToFloat2(this uint2 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 ToFloat2(this uint3 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 ToFloat2(this uint4 value) => new(value.x, value.y);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 ToFloat2(this float2 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 ToFloat2(this float3 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 ToFloat2(this float4 value) => new(value.x, value.y);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 ToFloat2(this Vector2 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 ToFloat2(this Vector3 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 ToFloat2(this Vector4 value) => new(value.x, value.y);

        // ----- long / ulong / double -----
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 ToFloat2(this long2 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 ToFloat2(this long3 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 ToFloat2(this long4 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 ToFloat2(this ulong2 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 ToFloat2(this ulong3 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 ToFloat2(this ulong4 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 ToFloat2(this double2 value) => new((float)value.x, (float)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 ToFloat2(this double3 value) => new((float)value.x, (float)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 ToFloat2(this double4 value) => new((float)value.x, (float)value.y);

        #endregion

        #region float3

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 ToFloat3(this int2 value) => new(value.x, value.y, 0f);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 ToFloat3(this int3 value) => new(value.x, value.y, value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 ToFloat3(this int4 value) => new(value.x, value.y, value.z);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 ToFloat3(this Vector2Int value) => new(value.x, value.y, 0f);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 ToFloat3(this Vector3Int value) => new(value.x, value.y, value.z);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 ToFloat3(this uint2 value) => new(value.x, value.y, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 ToFloat3(this uint3 value) => new(value.x, value.y, value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 ToFloat3(this uint4 value) => new(value.x, value.y, value.z);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 ToFloat3(this float2 value) => new(value.x, value.y, 0f);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 ToFloat3(this float3 value) => new(value.x, value.y, value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 ToFloat3(this float4 value) => new(value.x, value.y, value.z);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 ToFloat3(this Vector2 value) => new(value.x, value.y, 0f);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 ToFloat3(this Vector3 value) => new(value.x, value.y, value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 ToFloat3(this Vector4 value) => new(value.x, value.y, value.z);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 ToFloat3(this Color color) => new(color.r, color.g, color.b);

        // ----- long / ulong / double -----
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 ToFloat3(this long2 value) => new(value.x, value.y, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 ToFloat3(this long3 value) => new(value.x, value.y, value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 ToFloat3(this long4 value) => new(value.x, value.y, value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 ToFloat3(this ulong2 value) => new(value.x, value.y, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 ToFloat3(this ulong3 value) => new(value.x, value.y, value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 ToFloat3(this ulong4 value) => new(value.x, value.y, value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 ToFloat3(this double2 value) => new((float)value.x, (float)value.y, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 ToFloat3(this double3 value) => new((float)value.x, (float)value.y, (float)value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 ToFloat3(this double4 value) => new((float)value.x, (float)value.y, (float)value.z);

        #endregion

        #region float4

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 ToFloat4(this int2 value) => new(value.x, value.y, 0f, 0f);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 ToFloat4(this int3 value) => new(value.x, value.y, value.z, 0f);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 ToFloat4(this int4 value) => new(value.x, value.y, value.z, value.w);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 ToFloat4(this Vector2Int value) => new(value.x, value.y, 0f, 0f);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 ToFloat4(this Vector3Int value) => new(value.x, value.y, value.z, 0f);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 ToFloat4(this uint2 value) => new(value.x, value.y, 0f, 0f);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 ToFloat4(this uint3 value) => new(value.x, value.y, value.z, 0f);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 ToFloat4(this uint4 value) => new(value.x, value.y, value.z, value.w);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 ToFloat4(this float2 value) => new(value.x, value.y, 0f, 0f);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 ToFloat4(this float3 value) => new(value.x, value.y, value.z, 0f);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 ToFloat4(this float4 value) => new(value.x, value.y, value.z, value.w);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 ToFloat4(this Vector2 value) => new(value.x, value.y, 0f, 0f);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 ToFloat4(this Vector3 value) => new(value.x, value.y, value.z, 0f);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 ToFloat4(this Vector4 value) => new(value.x, value.y, value.z, value.w);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 ToFloat4(this Color color) => new(color.r, color.g, color.b, color.a);

        // ----- long / ulong / double -----
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 ToFloat4(this long2 value) => new(value.x, value.y, 0, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 ToFloat4(this long3 value) => new(value.x, value.y, value.z, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 ToFloat4(this long4 value) => new(value.x, value.y, value.z, value.w);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 ToFloat4(this ulong2 value) => new(value.x, value.y, 0, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 ToFloat4(this ulong3 value) => new(value.x, value.y, value.z, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 ToFloat4(this ulong4 value) => new(value.x, value.y, value.z, value.w);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 ToFloat4(this double2 value) => new((float)value.x, (float)value.y, 0, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 ToFloat4(this double3 value) => new((float)value.x, (float)value.y, (float)value.z, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 ToFloat4(this double4 value) => new((float)value.x, (float)value.y, (float)value.z, (float)value.w);

        #endregion

        
        #region Vector2

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2 ToVector2(this int2 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2 ToVector2(this int3 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2 ToVector2(this int4 value) => new(value.x, value.y);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2 ToVector2(this Vector2Int value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2 ToVector2(this Vector3Int value) => new(value.x, value.y);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2 ToVector2(this uint2 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2 ToVector2(this uint3 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2 ToVector2(this uint4 value) => new(value.x, value.y);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2 ToVector2(this float2 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2 ToVector2(this float3 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2 ToVector2(this float4 value) => new(value.x, value.y);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2 ToVector2(this Vector2 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2 ToVector2(this Vector3 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2 ToVector2(this Vector4 value) => new(value.x, value.y);

        // ----- long / ulong / double -----
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2 ToVector2(this long2 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2 ToVector2(this long3 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2 ToVector2(this long4 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2 ToVector2(this ulong2 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2 ToVector2(this ulong3 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2 ToVector2(this ulong4 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2 ToVector2(this double2 value) => new((float)value.x, (float)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2 ToVector2(this double3 value) => new((float)value.x, (float)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2 ToVector2(this double4 value) => new((float)value.x, (float)value.y);

        #endregion

        #region Vector3

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3 ToVector3(this int2 value) => new(value.x, value.y, 0f);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3 ToVector3(this int3 value) => new(value.x, value.y, value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3 ToVector3(this int4 value) => new(value.x, value.y, value.z);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3 ToVector3(this Vector2Int value) => new(value.x, value.y, 0f);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3 ToVector3(this Vector3Int value) => new(value.x, value.y, value.z);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3 ToVector3(this uint2 value) => new(value.x, value.y, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3 ToVector3(this uint3 value) => new(value.x, value.y, value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3 ToVector3(this uint4 value) => new(value.x, value.y, value.z);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3 ToVector3(this float2 value) => new(value.x, value.y, 0f);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3 ToVector3(this float3 value) => new(value.x, value.y, value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3 ToVector3(this float4 value) => new(value.x, value.y, value.z);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3 ToVector3(this Vector2 value) => new(value.x, value.y, 0f);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3 ToVector3(this Vector3 value) => new(value.x, value.y, value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3 ToVector3(this Vector4 value) => new(value.x, value.y, value.z);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3 ToVector3(this Color color) => new(color.r, color.g, color.b);

        // ----- long / ulong / double -----
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3 ToVector3(this long2 value) => new(value.x, value.y, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3 ToVector3(this long3 value) => new(value.x, value.y, value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3 ToVector3(this long4 value) => new(value.x, value.y, value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3 ToVector3(this ulong2 value) => new(value.x, value.y, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3 ToVector3(this ulong3 value) => new(value.x, value.y, value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3 ToVector3(this ulong4 value) => new(value.x, value.y, value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3 ToVector3(this double2 value) => new((float)value.x, (float)value.y, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3 ToVector3(this double3 value) => new((float)value.x, (float)value.y, (float)value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector3 ToVector3(this double4 value) => new((float)value.x, (float)value.y, (float)value.z);

        #endregion

        #region Vector4

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector4 ToVector4(this int2 value) => new(value.x, value.y, 0f, 0f);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector4 ToVector4(this int3 value) => new(value.x, value.y, value.z, 0f);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector4 ToVector4(this int4 value) => new(value.x, value.y, value.z, value.w);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector4 ToVector4(this Vector2Int value) => new(value.x, value.y, 0f, 0f);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector4 ToVector4(this Vector3Int value) => new(value.x, value.y, value.z, 0f);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector4 ToVector4(this uint2 value) => new(value.x, value.y, 0f, 0f);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector4 ToVector4(this uint3 value) => new(value.x, value.y, value.z, 0f);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector4 ToVector4(this uint4 value) => new(value.x, value.y, value.z, value.w);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector4 ToVector4(this float2 value) => new(value.x, value.y, 0f, 0f);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector4 ToVector4(this float3 value) => new(value.x, value.y, value.z, 0f);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector4 ToVector4(this float4 value) => new(value.x, value.y, value.z, value.w);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector4 ToVector4(this Vector2 value) => new(value.x, value.y, 0f, 0f);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector4 ToVector4(this Vector3 value) => new(value.x, value.y, value.z, 0f);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector4 ToVector4(this Vector4 value) => new(value.x, value.y, value.z, value.w);


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector4 ToVector4(this Color color) => new(color.r, color.g, color.b, color.a);

        // ----- long / ulong / double -----
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector4 ToVector4(this long2 value) => new(value.x, value.y, 0, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector4 ToVector4(this long3 value) => new(value.x, value.y, value.z, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector4 ToVector4(this long4 value) => new(value.x, value.y, value.z, value.w);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector4 ToVector4(this ulong2 value) => new(value.x, value.y, 0, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector4 ToVector4(this ulong3 value) => new(value.x, value.y, value.z, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector4 ToVector4(this ulong4 value) => new(value.x, value.y, value.z, value.w);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector4 ToVector4(this double2 value) => new((float)value.x, (float)value.y, 0, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector4 ToVector4(this double3 value) => new((float)value.x, (float)value.y, (float)value.z, 0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector4 ToVector4(this double4 value) => new((float)value.x, (float)value.y, (float)value.z, (float)value.w);

        #endregion

        
        #region Color

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Color ToColor(this float3 value) => new(value.x, value.y, value.z, 1f);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Color ToColor(this float4 value) => new(value.x, value.y, value.z, value.w);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Color ToColor(this Vector3 value) => new(value.x, value.y, value.z, 1f);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Color ToColor(this Vector4 value) => new(value.x, value.y, value.z, value.w);

        #endregion
        
        
        #region long2

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long2 ToLong2(this int2 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long2 ToLong2(this int3 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long2 ToLong2(this int4 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long2 ToLong2(this uint2 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long2 ToLong2(this uint3 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long2 ToLong2(this uint4 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long2 ToLong2(this float2 value) => new((long)value.x, (long)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long2 ToLong2(this float3 value) => new((long)value.x, (long)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long2 ToLong2(this float4 value) => new((long)value.x, (long)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long2 ToLong2(this Vector2Int value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long2 ToLong2(this Vector3Int value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long2 ToLong2(this Vector2 value) => new((long)value.x, (long)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long2 ToLong2(this Vector3 value) => new((long)value.x, (long)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long2 ToLong2(this Vector4 value) => new((long)value.x, (long)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long2 ToLong2(this long2 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long2 ToLong2(this long3 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long2 ToLong2(this long4 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long2 ToLong2(this ulong2 value) => new((long)value.x, (long)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long2 ToLong2(this ulong3 value) => new((long)value.x, (long)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long2 ToLong2(this ulong4 value) => new((long)value.x, (long)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long2 ToLong2(this double2 value) => new((long)value.x, (long)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long2 ToLong2(this double3 value) => new((long)value.x, (long)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long2 ToLong2(this double4 value) => new((long)value.x, (long)value.y);

        #endregion

        #region long3

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long3 ToLong3(this int2 value) => new(value.x, value.y, 0L);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long3 ToLong3(this int3 value) => new(value.x, value.y, value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long3 ToLong3(this int4 value) => new(value.x, value.y, value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long3 ToLong3(this uint2 value) => new(value.x, value.y, 0L);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long3 ToLong3(this uint3 value) => new(value.x, value.y, value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long3 ToLong3(this uint4 value) => new(value.x, value.y, value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long3 ToLong3(this float2 value) => new((long)value.x, (long)value.y, 0L);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long3 ToLong3(this float3 value) => new((long)value.x, (long)value.y, (long)value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long3 ToLong3(this float4 value) => new((long)value.x, (long)value.y, (long)value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long3 ToLong3(this Vector2Int value) => new(value.x, value.y, 0L);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long3 ToLong3(this Vector3Int value) => new(value.x, value.y, value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long3 ToLong3(this Vector2 value) => new((long)value.x, (long)value.y, 0L);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long3 ToLong3(this Vector3 value) => new((long)value.x, (long)value.y, (long)value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long3 ToLong3(this Vector4 value) => new((long)value.x, (long)value.y, (long)value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long3 ToLong3(this long2 value) => new(value.x, value.y, 0L);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long3 ToLong3(this long3 value) => new(value.x, value.y, value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long3 ToLong3(this long4 value) => new(value.x, value.y, value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long3 ToLong3(this ulong2 value) => new((long)value.x, (long)value.y, 0L);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long3 ToLong3(this ulong3 value) => new((long)value.x, (long)value.y, (long)value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long3 ToLong3(this ulong4 value) => new((long)value.x, (long)value.y, (long)value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long3 ToLong3(this double2 value) => new((long)value.x, (long)value.y, 0L);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long3 ToLong3(this double3 value) => new((long)value.x, (long)value.y, (long)value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long3 ToLong3(this double4 value) => new((long)value.x, (long)value.y, (long)value.z);

        #endregion

        #region long4

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long4 ToLong4(this int2 value) => new(value.x, value.y, 0L, 0L);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long4 ToLong4(this int3 value) => new(value.x, value.y, value.z, 0L);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long4 ToLong4(this int4 value) => new(value.x, value.y, value.z, value.w);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long4 ToLong4(this uint2 value) => new(value.x, value.y, 0L, 0L);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long4 ToLong4(this uint3 value) => new(value.x, value.y, value.z, 0L);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long4 ToLong4(this uint4 value) => new(value.x, value.y, value.z, value.w);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long4 ToLong4(this float2 value) => new((long)value.x, (long)value.y, 0L, 0L);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long4 ToLong4(this float3 value) => new((long)value.x, (long)value.y, (long)value.z, 0L);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long4 ToLong4(this float4 value) => new((long)value.x, (long)value.y, (long)value.z, (long)value.w);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long4 ToLong4(this Vector2Int value) => new(value.x, value.y, 0L, 0L);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long4 ToLong4(this Vector3Int value) => new(value.x, value.y, value.z, 0L);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long4 ToLong4(this Vector2 value) => new((long)value.x, (long)value.y, 0L, 0L);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long4 ToLong4(this Vector3 value) => new((long)value.x, (long)value.y, (long)value.z, 0L);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long4 ToLong4(this Vector4 value) => new((long)value.x, (long)value.y, (long)value.z, (long)value.w);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long4 ToLong4(this long2 value) => new(value.x, value.y, 0L, 0L);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long4 ToLong4(this long3 value) => new(value.x, value.y, value.z, 0L);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long4 ToLong4(this long4 value) => new(value.x, value.y, value.z, value.w);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long4 ToLong4(this ulong2 value) => new((long)value.x, (long)value.y, 0L, 0L);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long4 ToLong4(this ulong3 value) => new((long)value.x, (long)value.y, (long)value.z, 0L);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long4 ToLong4(this ulong4 value) => new((long)value.x, (long)value.y, (long)value.z, (long)value.w);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long4 ToLong4(this double2 value) => new((long)value.x, (long)value.y, 0L, 0L);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long4 ToLong4(this double3 value) => new((long)value.x, (long)value.y, (long)value.z, 0L);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long4 ToLong4(this double4 value) => new((long)value.x, (long)value.y, (long)value.z, (long)value.w);

        #endregion

        
        #region ulong2

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong2 ToULong2(this int2 value) => new((ulong)value.x, (ulong)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong2 ToULong2(this int3 value) => new((ulong)value.x, (ulong)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong2 ToULong2(this int4 value) => new((ulong)value.x, (ulong)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong2 ToULong2(this uint2 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong2 ToULong2(this uint3 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong2 ToULong2(this uint4 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong2 ToULong2(this float2 value) => new((ulong)value.x, (ulong)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong2 ToULong2(this float3 value) => new((ulong)value.x, (ulong)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong2 ToULong2(this float4 value) => new((ulong)value.x, (ulong)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong2 ToULong2(this Vector2Int value) => new((ulong)value.x, (ulong)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong2 ToULong2(this Vector3Int value) => new((ulong)value.x, (ulong)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong2 ToULong2(this Vector2 value) => new((ulong)value.x, (ulong)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong2 ToULong2(this Vector3 value) => new((ulong)value.x, (ulong)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong2 ToULong2(this Vector4 value) => new((ulong)value.x, (ulong)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong2 ToULong2(this long2 value) => new((ulong)value.x, (ulong)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong2 ToULong2(this long3 value) => new((ulong)value.x, (ulong)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong2 ToULong2(this long4 value) => new((ulong)value.x, (ulong)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong2 ToULong2(this ulong2 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong2 ToULong2(this ulong3 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong2 ToULong2(this ulong4 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong2 ToULong2(this double2 value) => new((ulong)value.x, (ulong)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong2 ToULong2(this double3 value) => new((ulong)value.x, (ulong)value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong2 ToULong2(this double4 value) => new((ulong)value.x, (ulong)value.y);

        #endregion

        #region ulong3

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong3 ToULong3(this int2 value) => new((ulong)value.x, (ulong)value.y, 0UL);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong3 ToULong3(this int3 value) => new((ulong)value.x, (ulong)value.y, (ulong)value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong3 ToULong3(this int4 value) => new((ulong)value.x, (ulong)value.y, (ulong)value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong3 ToULong3(this uint2 value) => new(value.x, value.y, 0UL);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong3 ToULong3(this uint3 value) => new(value.x, value.y, value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong3 ToULong3(this uint4 value) => new(value.x, value.y, value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong3 ToULong3(this float2 value) => new((ulong)value.x, (ulong)value.y, 0UL);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong3 ToULong3(this float3 value) => new((ulong)value.x, (ulong)value.y, (ulong)value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong3 ToULong3(this float4 value) => new((ulong)value.x, (ulong)value.y, (ulong)value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong3 ToULong3(this Vector2Int value) => new((ulong)value.x, (ulong)value.y, 0UL);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong3 ToULong3(this Vector3Int value) => new((ulong)value.x, (ulong)value.y, (ulong)value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong3 ToULong3(this Vector2 value) => new((ulong)value.x, (ulong)value.y, 0UL);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong3 ToULong3(this Vector3 value) => new((ulong)value.x, (ulong)value.y, (ulong)value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong3 ToULong3(this Vector4 value) => new((ulong)value.x, (ulong)value.y, (ulong)value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong3 ToULong3(this long2 value) => new((ulong)value.x, (ulong)value.y, 0UL);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong3 ToULong3(this long3 value) => new((ulong)value.x, (ulong)value.y, (ulong)value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong3 ToULong3(this long4 value) => new((ulong)value.x, (ulong)value.y, (ulong)value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong3 ToULong3(this ulong2 value) => new(value.x, value.y, 0UL);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong3 ToULong3(this ulong3 value) => new(value.x, value.y, value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong3 ToULong3(this ulong4 value) => new(value.x, value.y, value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong3 ToULong3(this double2 value) => new((ulong)value.x, (ulong)value.y, 0UL);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong3 ToULong3(this double3 value) => new((ulong)value.x, (ulong)value.y, (ulong)value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong3 ToULong3(this double4 value) => new((ulong)value.x, (ulong)value.y, (ulong)value.z);

        #endregion

        #region ulong4

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong4 ToULong4(this int2 value) => new((ulong)value.x, (ulong)value.y, 0UL, 0UL);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong4 ToULong4(this int3 value) => new((ulong)value.x, (ulong)value.y, (ulong)value.z, 0UL);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong4 ToULong4(this int4 value) => new((ulong)value.x, (ulong)value.y, (ulong)value.z, (ulong)value.w);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong4 ToULong4(this uint2 value) => new(value.x, value.y, 0UL, 0UL);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong4 ToULong4(this uint3 value) => new(value.x, value.y, value.z, 0UL);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong4 ToULong4(this uint4 value) => new(value.x, value.y, value.z, value.w);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong4 ToULong4(this float2 value) => new((ulong)value.x, (ulong)value.y, 0UL, 0UL);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong4 ToULong4(this float3 value) => new((ulong)value.x, (ulong)value.y, (ulong)value.z, 0UL);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong4 ToULong4(this float4 value) => new((ulong)value.x, (ulong)value.y, (ulong)value.z, (ulong)value.w);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong4 ToULong4(this Vector2Int value) => new((ulong)value.x, (ulong)value.y, 0UL, 0UL);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong4 ToULong4(this Vector3Int value) => new((ulong)value.x, (ulong)value.y, (ulong)value.z, 0UL);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong4 ToULong4(this Vector2 value) => new((ulong)value.x, (ulong)value.y, 0UL, 0UL);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong4 ToULong4(this Vector3 value) => new((ulong)value.x, (ulong)value.y, (ulong)value.z, 0UL);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong4 ToULong4(this Vector4 value) => new((ulong)value.x, (ulong)value.y, (ulong)value.z, (ulong)value.w);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong4 ToULong4(this long2 value) => new((ulong)value.x, (ulong)value.y, 0UL, 0UL);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong4 ToULong4(this long3 value) => new((ulong)value.x, (ulong)value.y, (ulong)value.z, 0UL);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong4 ToULong4(this long4 value) => new((ulong)value.x, (ulong)value.y, (ulong)value.z, (ulong)value.w);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong4 ToULong4(this ulong2 value) => new(value.x, value.y, 0UL, 0UL);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong4 ToULong4(this ulong3 value) => new(value.x, value.y, value.z, 0UL);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong4 ToULong4(this ulong4 value) => new(value.x, value.y, value.z, value.w);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong4 ToULong4(this double2 value) => new((ulong)value.x, (ulong)value.y, 0UL, 0UL);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong4 ToULong4(this double3 value) => new((ulong)value.x, (ulong)value.y, (ulong)value.z, 0UL);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong4 ToULong4(this double4 value) => new((ulong)value.x, (ulong)value.y, (ulong)value.z, (ulong)value.w);

        #endregion

        
        #region double2

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double2 ToDouble2(this int2 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double2 ToDouble2(this int3 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double2 ToDouble2(this int4 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double2 ToDouble2(this uint2 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double2 ToDouble2(this uint3 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double2 ToDouble2(this uint4 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double2 ToDouble2(this float2 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double2 ToDouble2(this float3 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double2 ToDouble2(this float4 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double2 ToDouble2(this Vector2Int value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double2 ToDouble2(this Vector3Int value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double2 ToDouble2(this Vector2 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double2 ToDouble2(this Vector3 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double2 ToDouble2(this Vector4 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double2 ToDouble2(this long2 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double2 ToDouble2(this long3 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double2 ToDouble2(this long4 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double2 ToDouble2(this ulong2 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double2 ToDouble2(this ulong3 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double2 ToDouble2(this ulong4 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double2 ToDouble2(this double2 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double2 ToDouble2(this double3 value) => new(value.x, value.y);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double2 ToDouble2(this double4 value) => new(value.x, value.y);

        #endregion

        #region double3

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double3 ToDouble3(this int2 value) => new(value.x, value.y, 0.0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double3 ToDouble3(this int3 value) => new(value.x, value.y, value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double3 ToDouble3(this int4 value) => new(value.x, value.y, value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double3 ToDouble3(this uint2 value) => new(value.x, value.y, 0.0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double3 ToDouble3(this uint3 value) => new(value.x, value.y, value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double3 ToDouble3(this uint4 value) => new(value.x, value.y, value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double3 ToDouble3(this float2 value) => new(value.x, value.y, 0.0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double3 ToDouble3(this float3 value) => new(value.x, value.y, value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double3 ToDouble3(this float4 value) => new(value.x, value.y, value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double3 ToDouble3(this Vector2Int value) => new(value.x, value.y, 0.0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double3 ToDouble3(this Vector3Int value) => new(value.x, value.y, value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double3 ToDouble3(this Vector2 value) => new(value.x, value.y, 0.0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double3 ToDouble3(this Vector3 value) => new(value.x, value.y, value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double3 ToDouble3(this Vector4 value) => new(value.x, value.y, value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double3 ToDouble3(this long2 value) => new(value.x, value.y, 0.0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double3 ToDouble3(this long3 value) => new(value.x, value.y, value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double3 ToDouble3(this long4 value) => new(value.x, value.y, value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double3 ToDouble3(this ulong2 value) => new(value.x, value.y, 0.0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double3 ToDouble3(this ulong3 value) => new(value.x, value.y, value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double3 ToDouble3(this ulong4 value) => new(value.x, value.y, value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double3 ToDouble3(this double2 value) => new(value.x, value.y, 0.0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double3 ToDouble3(this double3 value) => new(value.x, value.y, value.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double3 ToDouble3(this double4 value) => new(value.x, value.y, value.z);

        #endregion

        #region double4

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double4 ToDouble4(this int2 value) => new(value.x, value.y, 0.0, 0.0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double4 ToDouble4(this int3 value) => new(value.x, value.y, value.z, 0.0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double4 ToDouble4(this int4 value) => new(value.x, value.y, value.z, value.w);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double4 ToDouble4(this uint2 value) => new(value.x, value.y, 0.0, 0.0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double4 ToDouble4(this uint3 value) => new(value.x, value.y, value.z, 0.0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double4 ToDouble4(this uint4 value) => new(value.x, value.y, value.z, value.w);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double4 ToDouble4(this float2 value) => new(value.x, value.y, 0.0, 0.0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double4 ToDouble4(this float3 value) => new(value.x, value.y, value.z, 0.0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double4 ToDouble4(this float4 value) => new(value.x, value.y, value.z, value.w);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double4 ToDouble4(this Vector2Int value) => new(value.x, value.y, 0.0, 0.0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double4 ToDouble4(this Vector3Int value) => new(value.x, value.y, value.z, 0.0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double4 ToDouble4(this Vector2 value) => new(value.x, value.y, 0.0, 0.0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double4 ToDouble4(this Vector3 value) => new(value.x, value.y, value.z, 0.0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double4 ToDouble4(this Vector4 value) => new(value.x, value.y, value.z, value.w);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double4 ToDouble4(this long2 value) => new(value.x, value.y, 0.0, 0.0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double4 ToDouble4(this long3 value) => new(value.x, value.y, value.z, 0.0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double4 ToDouble4(this long4 value) => new(value.x, value.y, value.z, value.w);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double4 ToDouble4(this ulong2 value) => new(value.x, value.y, 0.0, 0.0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double4 ToDouble4(this ulong3 value) => new(value.x, value.y, value.z, 0.0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double4 ToDouble4(this ulong4 value) => new(value.x, value.y, value.z, value.w);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double4 ToDouble4(this double2 value) => new(value.x, value.y, 0.0, 0.0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double4 ToDouble4(this double3 value) => new(value.x, value.y, value.z, 0.0);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double4 ToDouble4(this double4 value) => new(value.x, value.y, value.z, value.w);

        #endregion
    }
}