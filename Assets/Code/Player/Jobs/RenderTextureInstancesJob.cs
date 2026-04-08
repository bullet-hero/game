using BH.Player.Components;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Rendering;
using Unity.Transforms;

namespace BH.Player.Jobs
{
    [BurstCompile]
    public struct RenderTextureInstancesJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<Entity> Entities;
        [ReadOnly] public NativeArray<int> MaterialIds;
        
        public NativeArray<float4> TexturesClr;
        
        [NativeDisableParallelForRestriction] public ComponentLookup<Parent> ParentLookup;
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
                transform.Multiply(parentTransform);
            }
            
            LocalToWorldLookup.GetRefRW(entity).ValueRW = new LocalToWorld { Value = transform.TRS() };
            
            ColorLookup.GetRefRW(entity).ValueRW = new URPMaterialPropertyBaseColor { Value = TexturesClr[index] };

            MaterialMeshInfoLookup.GetRefRW(entity).ValueRW = new MaterialMeshInfo 
                { Material = MaterialIds[index], Mesh = -1, SubMesh = 0, };
        }
    }
}