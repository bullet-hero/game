using System.Runtime.CompilerServices;
using Unity.Mathematics;
using UnityEngine.Assertions;

// ReSharper disable InconsistentNaming

namespace BH.Shared.Spatial
{
    public readonly struct VoxelSpace2_32
    {
        public readonly float2 InvCellSize;
        public readonly float2 Min;
        public readonly uint2 Space;

        public uint SpaceCount => Space.x * Space.y;

        public VoxelSpace2_32(float2 cellSize, float2 min, float2 max)
        {
            Assert.IsTrue(math.all(cellSize > float2.zero));

            InvCellSize = 1f / cellSize;
            Min = min;

            var size = (max - min) * InvCellSize;
            Assert.IsTrue(math.all(size >= float2.zero & size <= new float2(uint.MaxValue)),
                $"{nameof(VoxelSpace2_32)} size out of range: {size}");

            Space = (uint2)math.ceil(size);
            Assert.IsTrue((ulong)Space.x * Space.y <= uint.MaxValue,
                $"{nameof(VoxelSpace2_32)} SpaceCount overflow: {Space}");
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public SpatialHash32 IndexCellHash(uint2 cell)
            => new(cell.y * Space.x + cell.x);

        public SpatialHash32 IndexPointHash(float2 pos)
        {
            var cell = SpatialUtils.WorldToCell32(pos, Min, InvCellSize);
            Assert.IsTrue(math.all(cell < Space));
            return IndexCellHash(cell);
        }
    }
}