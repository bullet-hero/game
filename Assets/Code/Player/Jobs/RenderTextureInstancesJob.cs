using BH.Player.Components;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Transforms;

namespace BH.Player.Jobs
{
    [BurstCompile]
    public struct RenderTextureInstancesJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<Entity> Entities;
        
        [NativeDisableParallelForRestriction]
        public ComponentLookup<Parent> ParentLookup;
        [NativeDisableParallelForRestriction]
        public ComponentLookup<LocalToWorld> LocalToWorldLookup;
        [NativeDisableParallelForRestriction]
        public ComponentLookup<InstanceTransform> InstanceTransformLookup;

        public RenderTextureInstancesJob(NativeArray<Entity> entities, ComponentLookup<Parent> parentLookup, 
            ComponentLookup<LocalToWorld> localToWorldLookup, ComponentLookup<InstanceTransform> instanceTransformLookup)
        {
            Entities = entities;
            ParentLookup = parentLookup;
            LocalToWorldLookup = localToWorldLookup;
            InstanceTransformLookup = instanceTransformLookup;
        }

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
            // Ecb.SetComponent(index, entity, new URPMaterialPropertyBaseColor { Value = Clr[index] }); // TODO add clr
        }
    }
}