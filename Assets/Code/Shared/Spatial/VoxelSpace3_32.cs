using System.Runtime.CompilerServices;
using BH.Shared.Extensions;
using Unity.Mathematics;
using UnityEngine.Assertions;

// ReSharper disable InconsistentNaming

namespace BH.Shared.Spatial
{
    public readonly struct VoxelSpace3_32
    {
        public readonly float3 InvCellSize;
        public readonly float3 Min;
        public readonly uint3 Space;
        
        public uint SpaceCount => Space.x * Space.y * Space.z;

        public VoxelSpace3_32(float3 cellSize, float3 min, float3 max)
        {
            Assert.IsTrue(math.all(cellSize > float3.zero));
            
            InvCellSize = 1f / cellSize;
            Min = min;
            
            var size = (max - min) * InvCellSize;
            Assert.IsTrue(math.all(size >= float3.zero & size <= new float3(uint.MaxValue)),
                $"{nameof(VoxelSpace3_32)} size out of range: {size}");
            
            Space = math.ceil(size).ToUInt3();
            
            Assert.IsTrue(Space.z == 0 || (ulong)Space.x * Space.y <= uint.MaxValue / Space.z,
                $"{nameof(VoxelSpace3_32)} SpaceCount overflow: {Space}");
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public SpatialHash32 IndexCellHash(uint3 cell)
            => new(cell.z * Space.x * Space.y + cell.y * Space.x + cell.x);
        
        public SpatialHash32 IndexPointHash(float3 pos)
        {
            var cell = SpatialUtils.WorldToCell32(pos, Min, InvCellSize);
            Assert.IsTrue(math.all(cell < Space));
            return IndexCellHash(cell);
        }
    }
}