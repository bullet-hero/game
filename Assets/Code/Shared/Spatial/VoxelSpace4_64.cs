// VoxelSpace4_64.cs
using System.Runtime.CompilerServices;
using Unity.Mathematics;
using UnityEngine.Assertions;

// ReSharper disable InconsistentNaming

namespace BH.Shared.Spatial
{
    public readonly struct VoxelSpace4_64
    {
        public readonly double4 InvCellSize;
        public readonly double4 Min;
        public readonly ulong4 Space;

        public ulong SpaceCount => Space.x * Space.y * Space.z * Space.w;

        public VoxelSpace4_64(double4 cellSize, double4 min, double4 max)
        {
            Assert.IsTrue(math.all(cellSize > double4.zero));

            InvCellSize = 1f / cellSize;
            Min = min;

            var size = (max - min) * InvCellSize;
            Assert.IsTrue(math.all(size >= double4.zero & size <= new double4(ulong.MaxValue)),
                $"{nameof(VoxelSpace4_64)} size out of range: {size}");

            Space = (ulong4)math.ceil(size);
            
            if (math.all(Space != ulong4.zero))
            {
                Assert.IsTrue(Space.x <= ulong.MaxValue / Space.y,
                    $"{nameof(VoxelSpace4_64)} overflow in xy: {Space.x}*{Space.y}");
                Assert.IsTrue(Space.x * Space.y <= ulong.MaxValue / Space.z,
                    $"{nameof(VoxelSpace4_64)} overflow in xyz: {Space.x * Space.y}*{Space.z}");
                Assert.IsTrue(Space.x * Space.y * Space.z <= ulong.MaxValue / Space.w,
                    $"{nameof(VoxelSpace4_64)} SpaceCount overflow: {Space.x * Space.y * Space.z}*{Space.w}");
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public SpatialHash64 IndexCellHash(ulong4 cell)
        {
            ulong xy = Space.x * Space.y;
            ulong xyz = xy * Space.z;
            return new SpatialHash64(cell.w * xyz + cell.z * xy + cell.y * Space.x + cell.x);
        }

        public SpatialHash64 IndexPointHash(double4 pos)
        {
            var cell = SpatialUtils.WorldToCell64(pos, Min, InvCellSize);
            Assert.IsTrue(math.all(cell < Space));
            return IndexCellHash(cell);
        }
    }
}