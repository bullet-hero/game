// VoxelSpace2_64.cs
using System.Runtime.CompilerServices;
using Unity.Mathematics;
using UnityEngine.Assertions;

// ReSharper disable InconsistentNaming

namespace BH.Shared.Spatial
{
    public readonly struct VoxelSpace2_64
    {
        public readonly double2 InvCellSize;
        public readonly double2 Min;
        public readonly ulong2 Space;

        public ulong SpaceCount => Space.x * Space.y;

        public VoxelSpace2_64(double2 cellSize, double2 min, double2 max)
        {
            Assert.IsTrue(math.all(cellSize > double2.zero));

            InvCellSize = 1f / cellSize;
            Min = min;

            var size = (max - min) * InvCellSize;
            Assert.IsTrue(math.all(size >= double2.zero & size <= new double2(ulong.MaxValue)),
                $"{nameof(VoxelSpace2_64)} size out of range: {size}");

            Space = (ulong2)math.ceil(size);
            
            if (math.all(Space != ulong2.zero))
            {
                Assert.IsTrue(Space.x <= ulong.MaxValue / Space.y,
                    $"{nameof(VoxelSpace2_64)} SpaceCount overflow: {Space}");
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public SpatialHash64 IndexCellHash(ulong2 cell)
            => new(cell.y * Space.x + cell.x);

        public SpatialHash64 IndexPointHash(double2 pos)
        {
            var cell = SpatialUtils.WorldToCell64(pos, Min, InvCellSize);
            Assert.IsTrue(math.all(cell < Space));
            return IndexCellHash(cell);
        }
    }
}