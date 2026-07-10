using System.Runtime.CompilerServices;
using Unity.Mathematics;
using UnityEngine.Assertions;

// ReSharper disable InconsistentNaming

namespace BH.Shared.Spatial
{
    public readonly struct VoxelSpace4_32
    {
        public readonly float4 InvCellSize;
        public readonly float4 Min;
        public readonly uint4 Space;

        public uint SpaceCount => Space.x * Space.y * Space.z * Space.w;

        public VoxelSpace4_32(float4 cellSize, float4 min, float4 max)
        {
            Assert.IsTrue(math.all(cellSize > float4.zero));

            InvCellSize = 1f / cellSize;
            Min = min;

            var size = (max - min) * InvCellSize;
            Assert.IsTrue(math.all(size >= float4.zero & size <= new float4(uint.MaxValue)),
                $"{nameof(VoxelSpace4_32)} size out of range: {size}");

            Space = (uint4)math.ceil(size);
            
            Assert.IsTrue((ulong)Space.x * Space.y <= uint.MaxValue,
                $"{nameof(VoxelSpace4_32)} overflow in xy: {Space.x}*{Space.y}");
            Assert.IsTrue((ulong)Space.x * Space.y * Space.z <= uint.MaxValue,
                $"{nameof(VoxelSpace4_32)} overflow in xyz: {Space.x}*{Space.y}*{Space.z}");
            Assert.IsTrue(Space.w == 0 || (ulong)Space.x * Space.y * Space.z <= uint.MaxValue / Space.w,
                $"{nameof(VoxelSpace4_32)} SpaceCount overflow: {Space}");
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public SpatialHash32 IndexCellHash(uint4 cell)
        {
            uint xy = Space.x * Space.y;
            uint xyz = xy * Space.z;
            return new SpatialHash32(cell.w * xyz + cell.z * xy + cell.y * Space.x + cell.x);
        }

        public SpatialHash32 IndexPointHash(float4 pos)
        {
            var cell = SpatialUtils.WorldToCell32(pos, Min, InvCellSize);
            Assert.IsTrue(math.all(cell < Space));
            return IndexCellHash(cell);
        }
    }
}