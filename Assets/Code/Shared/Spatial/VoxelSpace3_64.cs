using System.Runtime.CompilerServices;
using BH.Shared.Extensions;
using Unity.Mathematics;
using UnityEngine.Assertions;

// ReSharper disable InconsistentNaming

namespace BH.Shared.Spatial
{
    public readonly struct VoxelSpace3_64
    {
        public readonly double3 InvCellSize;
        public readonly double3 Min;
        public readonly ulong3 Space;
        
        public ulong SpaceCount => Space.x * Space.y * Space.z;

        public VoxelSpace3_64(double3 cellSize, double3 min, double3 max)
        {
            Assert.IsTrue(math.all(cellSize > double3.zero));
            
            InvCellSize = 1f / cellSize;
            Min = min;
            
            var size = (max - min) * InvCellSize;
            Assert.IsTrue(math.all(size >= double3.zero & size <= new double3(ulong.MaxValue)),
                $"{nameof(VoxelSpace3_64)} size out of range: {size}");
            
            Space = math.ceil(size).ToULong3();
            
            if (math.all(Space != ulong3.zero))
            {
                Assert.IsTrue(Space.x <= ulong.MaxValue / Space.y,
                    $"{nameof(VoxelSpace3_64)} overflow in xy: {Space.x} * {Space.y}");
                Assert.IsTrue(Space.x * Space.y <= ulong.MaxValue / Space.z,
                    $"{nameof(VoxelSpace3_64)} SpaceCount overflow: {Space}");
            }
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public SpatialHash64 IndexCellHash(ulong3 cell)
            => new(cell.z * Space.x * Space.y + cell.y * Space.x + cell.x);
        
        public SpatialHash64 IndexPointHash(double3 pos)
        {
            var cell = SpatialUtils.WorldToCell64(pos, Min, InvCellSize);
            Assert.IsTrue(math.all(cell < Space));
            return IndexCellHash(cell);
        }
    }
}