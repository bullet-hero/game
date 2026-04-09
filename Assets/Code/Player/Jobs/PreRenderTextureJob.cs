using BH.Player.Components;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Rendering;
using Unity.Transforms;

namespace BH.Player.Jobs
{
    [BurstCompile]
    public struct PreRenderTextureJob : IJobParallelFor
    {
        [ReadOnly] public int CurrentCount;
        [ReadOnly] public Entity RootEntity;
        
        [ReadOnly] public NativeArray<Entity> Entities;
        [ReadOnly] public NativeArray<int> FrameParentIndexes;
        
        [ReadOnly] public NativeArray<bool> VisibleMask;
        [ReadOnly] public NativeArray<InstanceTransform> Transforms;
        
        [NativeDisableParallelForRestriction] public ComponentLookup<InstanceTransform> InstanceTransformLookup;
        [NativeDisableParallelForRestriction] public ComponentLookup<Parent> ParentLookup;
        [NativeDisableParallelForRestriction] public ComponentLookup<MaterialMeshInfo> MaterialMeshInfoLookup;
        
        public void Execute(int index)
        {
            var entity = Entities[index];
            
            if (index >= CurrentCount) // set for inactive
            {
                InstanceTransformLookup.GetRefRW(entity).ValueRW = InstanceTransform.Default;
                ParentLookup.GetRefRW(entity).ValueRW = new Parent { Value = RootEntity };
                MaterialMeshInfoLookup.GetEnabledRefRW<MaterialMeshInfo>(entity).ValueRW = false;
                return;
            }
            
            var parentIndex = FrameParentIndexes[index];
            var parentEntity = parentIndex == -1 ? RootEntity : Entities[parentIndex];
            
            InstanceTransformLookup.GetRefRW(entity).ValueRW = Transforms[index];
            ParentLookup.GetRefRW(entity).ValueRW = new Parent { Value = parentEntity };
            MaterialMeshInfoLookup.GetEnabledRefRW<MaterialMeshInfo>(entity).ValueRW = VisibleMask[index];
        }
    }
}