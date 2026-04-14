using BH.Player.Models;
using BH.Player.Models.Groups;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Rendering;
using Unity.Transforms;

namespace BH.Player.Jobs
{
    // [BurstCompile(FloatPrecision.Low, FloatMode.Fast, OptimizeFor = OptimizeFor.Performance)]
    public struct RenderTextureInstancesJob : IJobParallelFor
    {
        [ReadOnly] public int CurrentCount;
        public InstancesFrameGroup InstancesFrame;
        public TextureInstancesFrameGroup TextureInstancesFrame;
        [ReadOnly] public NativeArray<Entity> Entities;
        
        [NativeDisableParallelForRestriction] public ComponentLookup<LocalToWorld> TransformLookup;
        [NativeDisableParallelForRestriction] public ComponentLookup<MaterialMeshInfo> MaterialMeshLookup;
        [NativeDisableParallelForRestriction] public ComponentLookup<URPMaterialPropertyBaseColor> ColorLookup;

        public void Execute(int index)
        {
            var entity = Entities[index];
            
            if (index >= CurrentCount) // set for inactive
            {
                MaterialMeshLookup.GetEnabledRefRW<MaterialMeshInfo>(entity).ValueRW = false;
                return;
            }
            
            var visible = InstancesFrame.VisibleMask[index];
            if (!visible) // set for no visible
            {
                MaterialMeshLookup.GetEnabledRefRW<MaterialMeshInfo>(entity).ValueRW = false;
                return;
            }
            
            // it's only rendering, other calculations (collisions) take data from build arrays
            TransformLookup.GetRefRW(entity).ValueRW = new LocalToWorld
                { Value = InstancesFrame.GlobalTransforms[index].TRS() };
            MaterialMeshLookup.GetRefRW(entity).ValueRW = new MaterialMeshInfo 
                { Material = TextureInstancesFrame.MaterialIds[index], Mesh = -1, SubMesh = 0, };
            ColorLookup.GetRefRW(entity).ValueRW = new URPMaterialPropertyBaseColor
                { Value = TextureInstancesFrame.TexturesClr[index] };
            
            MaterialMeshLookup.GetEnabledRefRW<MaterialMeshInfo>(entity).ValueRW = true;
        }
    }
}