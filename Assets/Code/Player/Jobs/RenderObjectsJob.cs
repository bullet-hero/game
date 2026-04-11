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
    public struct RenderObjectsJob : IJobParallelFor
    {
        [ReadOnly] public int CurrentCount;
        public FrameInstanceData InstanceData;
        [ReadOnly] public NativeArray<Entity> Entities;
        
        [NativeDisableParallelForRestriction] public ComponentLookup<InstanceTransform> InstanceTransformLookup;
        [NativeDisableParallelForRestriction] public ComponentLookup<InstanceParent> ParentLookup;
        [NativeDisableParallelForRestriction] public ComponentLookup<MaterialMeshInfo> MaterialMeshInfoLookup;
        
        public void Execute(int index)
        {
            var entity = Entities[index];
            
            if (index >= CurrentCount) // set for inactive
            {
                InstanceTransformLookup.GetRefRW(entity).ValueRW = InstanceTransform.Default;
                ParentLookup.GetRefRW(entity).ValueRW = new InstanceParent { Value = Entity.Null };
                MaterialMeshInfoLookup.GetEnabledRefRW<MaterialMeshInfo>(entity).ValueRW = false;
                return;
            }
            
            var parentIndex = InstanceData.ParentFrameIndexes[index];
            var parentEntity = parentIndex >= 0 ? Entities[parentIndex] : Entity.Null;
            
            InstanceTransformLookup.GetRefRW(entity).ValueRW = InstanceData.Transforms[index];
            ParentLookup.GetRefRW(entity).ValueRW = new InstanceParent { Value = parentEntity };
            MaterialMeshInfoLookup.GetEnabledRefRW<MaterialMeshInfo>(entity).ValueRW = InstanceData.VisibleMask[index];
        }
    }
}