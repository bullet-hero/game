using BH.Player.Components;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Transforms;

namespace BH.Player.Jobs
{
    [BurstCompile]
    public struct PreRenderTextureInstancesJob : IJobParallelFor
    {
        [ReadOnly] public int CurrentCount;
        [ReadOnly] public Entity RootEntity;
        [ReadOnly] public NativeArray<Entity> Entities;
        
        [ReadOnly] public NativeArray<int> FrameParentIndexes;
        [ReadOnly] public NativeArray<InstanceTransform> Transforms;
        
        [NativeDisableParallelForRestriction]
        public ComponentLookup<Parent> ParentLookup;
        [NativeDisableParallelForRestriction]
        public ComponentLookup<InstanceTransform> InstanceTransformLookup;

        public PreRenderTextureInstancesJob(int currentCount, Entity rootEntity, NativeArray<Entity> entities,
            NativeArray<InstanceTransform> transforms, NativeArray<int> frameParentIndexes,
            ComponentLookup<Parent> parentLookup, ComponentLookup<InstanceTransform> instanceTransformLookup)
        {
            CurrentCount = currentCount;
            RootEntity = rootEntity;
            Entities = entities;
            
            Transforms = transforms;
            FrameParentIndexes = frameParentIndexes;
            
            ParentLookup = parentLookup;
            InstanceTransformLookup = instanceTransformLookup;
        }
        
        public void Execute(int index)
        {
            var entity = Entities[index];
            
            if (index >= CurrentCount) // set for inactive
            {
                InstanceTransformLookup.GetRefRW(entity).ValueRW = InstanceTransform.Default;
                ParentLookup.GetRefRW(entity).ValueRW = new Parent { Value = RootEntity };
                return;
            }
            
            var parentIndex = FrameParentIndexes[index];
            var parentEntity = parentIndex == -1 ? RootEntity : Entities[parentIndex];
            
            InstanceTransformLookup.GetRefRW(entity).ValueRW = Transforms[index];
            ParentLookup.GetRefRW(entity).ValueRW = new Parent { Value = parentEntity };
        }
    }
}