using BH.Player.Math;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Transforms;

namespace BH.Player.Jobs
{
    [BurstCompile]
    public struct RenderTextureInstancesJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<Entity> Entities;
        [ReadOnly] public NativeArray<float3> Pos;
        [ReadOnly] public NativeArray<float> Rot;
        [ReadOnly] public NativeArray<float2> Sca;
        
        [NativeDisableParallelForRestriction]
        public ComponentLookup<Parent> ParentLookup;
        [NativeDisableParallelForRestriction]
        public ComponentLookup<LocalToWorld> LocalToWorldLookup;

        public RenderTextureInstancesJob(NativeArray<Entity> entities, 
            NativeArray<float3> pos, NativeArray<float> rot, NativeArray<float2> sca,
            ComponentLookup<Parent> parentLookup, ComponentLookup<LocalToWorld> localToWorldLookup)
        {
            Entities = entities;
            Pos = pos;
            Rot = rot;
            Sca = sca;
            
            ParentLookup = parentLookup;
            LocalToWorldLookup = localToWorldLookup;
        }

        public void Execute(int index)
        {
            // TODO for multiple parents, sorting by layers (0 - parents, 1 - children, 2 - grandchildren) is necessary.
            // Sorting every frame is not good, but every entity used as presentation,
            // therefore auto sorting will be used by default when instance data (pos, rot, sca, parents) is updated

            var entity = Entities[index];
            var trs = TextureInstanceMath.TRS(Pos[index], Rot[index], Sca[index]);

            var parent = ParentLookup.GetRefRO(entity);
            var localToWorld = LocalToWorldLookup.GetRefRW(entity);
            
            if (parent.ValueRO.Value != Entity.Null)
            {
                var parentLocalToWorld = LocalToWorldLookup.GetRefRO(parent.ValueRO.Value);
                trs = math.mul(parentLocalToWorld.ValueRO.Value, trs); // order is important
            }
            
            localToWorld.ValueRW = new LocalToWorld { Value = trs };
            // Ecb.SetComponent(index, entity, new URPMaterialPropertyBaseColor { Value = Clr[index] }); // TODO add clr
            // TransformHelpers.ComputeWorldTransformMatrix();
        }
    }
}