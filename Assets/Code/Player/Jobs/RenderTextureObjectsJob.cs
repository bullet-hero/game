using BH.Player.Models;
using BH.Player.Models.Data;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Rendering;
using Unity.Transforms;

namespace BH.Player.Jobs
{
    // [BurstCompile]
    public struct RenderTextureObjectsJob : IJobParallelFor
    {
        public FrameTextureInstanceData FrameTextureInstanceData;
        [ReadOnly] public NativeArray<Entity> Entities;
        
        [NativeDisableParallelForRestriction] public ComponentLookup<InstanceParent> ParentLookup;
        [NativeDisableParallelForRestriction] public ComponentLookup<URPMaterialPropertyBaseColor> ColorLookup;
        [NativeDisableParallelForRestriction] public ComponentLookup<LocalToWorld> LocalToWorldLookup;
        [NativeDisableParallelForRestriction] public ComponentLookup<MaterialMeshInfo> MaterialMeshInfoLookup;
        [ReadOnly] public ComponentLookup<InstanceTransform> InstanceTransformLookup;

        public void Execute(int index)
        {
            var entity = Entities[index];
            
            var currentEntity = entity;
            var transform = InstanceTransformLookup[entity];
            
            while (ParentLookup.TryGetComponent(currentEntity, out var parent) && parent.Value != Entity.Null)
            {
                currentEntity = parent.Value;
                
                var parentTransform = InstanceTransformLookup[currentEntity];
                transform.Apply(parentTransform);
            }
            
            LocalToWorldLookup.GetRefRW(entity).ValueRW = new LocalToWorld
                { Value = transform.TRS() };
            ColorLookup.GetRefRW(entity).ValueRW = new URPMaterialPropertyBaseColor
                { Value = FrameTextureInstanceData.TexturesClr[index] };
            MaterialMeshInfoLookup.GetRefRW(entity).ValueRW = new MaterialMeshInfo 
                { Material = FrameTextureInstanceData.MaterialIds[index], Mesh = -1, SubMesh = 0, };
        }
    }
}