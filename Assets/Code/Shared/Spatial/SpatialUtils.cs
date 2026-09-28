// SpatialUtils.cs - добавлены Assert на допустимые границы
using System.Runtime.CompilerServices;
using Unity.Mathematics;
using UnityEngine.Assertions;

namespace BH.Shared.Spatial
{
    public static class SpatialUtils
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint WorldToCell32(float worldAxis, float worldMin, float invCellSize)
        {
            var cell = (worldAxis - worldMin) * invCellSize;
            Assert.IsTrue(cell is >= 0f and <= uint.MaxValue,
                $"{nameof(WorldToCell32)} overflow: {cell} not in [0, {uint.MaxValue}]");
            return (uint)cell;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint2 WorldToCell32(float2 worldAxis, float2 worldMin, float2 invCellSize)
        {
            var cell = (worldAxis - worldMin) * invCellSize;
            Assert.IsTrue(math.all(cell >= 0f & cell <= uint.MaxValue),
                $"{nameof(WorldToCell32)} overflow: {cell} not in [0, {uint.MaxValue}]");
            return (uint2)cell;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint3 WorldToCell32(float3 worldAxis, float3 worldMin, float3 invCellSize)
        {
            var cell = (worldAxis - worldMin) * invCellSize;
            Assert.IsTrue(math.all(cell >= 0f & cell <= uint.MaxValue),
                $"{nameof(WorldToCell32)} overflow: {cell} not in [0, {uint.MaxValue}]");
            return (uint3)cell;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static uint4 WorldToCell32(float4 worldAxis, float4 worldMin, float4 invCellSize)
        {
            var cell = (worldAxis - worldMin) * invCellSize;
            Assert.IsTrue(math.all(cell >= 0f & cell <= uint.MaxValue),
                $"{nameof(WorldToCell32)} overflow: {cell} not in [0, {uint.MaxValue}]");
            return (uint4)cell;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong WorldToCell64(double worldAxis, double worldMin, double invCellSize)
        {
            var cell = (worldAxis - worldMin) * invCellSize;
            Assert.IsTrue(cell is >= 0.0 and <= ulong.MaxValue,
                $"{nameof(WorldToCell64)} overflow: {cell} not in [0, {ulong.MaxValue}]");
            return (ulong)cell;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong2 WorldToCell64(double2 worldAxis, double2 worldMin, double2 invCellSize)
        {
            var cell = (worldAxis - worldMin) * invCellSize;
            Assert.IsTrue(math.all(cell >= 0.0 & cell <= ulong.MaxValue),
                $"{nameof(WorldToCell64)} overflow: {cell} not in [0, {ulong.MaxValue}]");
            return (ulong2)cell;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong3 WorldToCell64(double3 worldAxis, double3 worldMin, double3 invCellSize)
        {
            var cell = (worldAxis - worldMin) * invCellSize;
            Assert.IsTrue(math.all(cell >= 0.0 & cell <= ulong.MaxValue),
                $"{nameof(WorldToCell64)} overflow: {cell} not in [0, {ulong.MaxValue}]");
            return (ulong3)cell;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong4 WorldToCell64(double4 worldAxis, double4 worldMin, double4 invCellSize)
        {
            var cell = (worldAxis - worldMin) * invCellSize;
            Assert.IsTrue(math.all(cell >= 0.0 & cell <= ulong.MaxValue),
                $"{nameof(WorldToCell64)} overflow: {cell} not in [0, {ulong.MaxValue}]");
            return (ulong4)cell;
        }
    }
}