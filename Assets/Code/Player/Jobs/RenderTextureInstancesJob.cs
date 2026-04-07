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
        [ReadOnly] public NativeArray<float2> Pos;
        [ReadOnly] public NativeArray<float> Rot;
        [ReadOnly] public NativeArray<float2> Sca;
        
        [NativeDisableParallelForRestriction]
        public ComponentLookup<Parent> ParentLookup;
        [NativeDisableParallelForRestriction]
        public ComponentLookup<LocalToWorld> LocalToWorldLookup;

        public RenderTextureInstancesJob(NativeArray<Entity> entities, 
            NativeArray<float2> pos, NativeArray<float> rot, NativeArray<float2> sca,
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
            var entity = Entities[index];
            
            var currentEntity = entity;
            var pos = Pos[index];
            var rot = Rot[index];
            var sca = Sca[index];
            var matrix = TextureInstanceMath.TRS(pos, rot, sca, 0f); // TODO layer
            
            while (ParentLookup.TryGetComponent(currentEntity, out var parent) && parent.Value != Entity.Null)
            {
                currentEntity = parent.Value;
                
                var parentMatrix = LocalToWorldLookup[parent.Value];
                matrix = math.mul(parentMatrix.Value, matrix); // TODO not optimal for 2D transforms
                
                // TODO enable when add parenting support for step 1 results (with pos/rot/sca)
                // var parentPos = Pos[index];
                // var parentRot = Rot[index];
                // var parentSca = Sca[index];
                // TextureInstanceMath.TRS2D(ref pos, ref rot, ref sca, parentPos, parentRot, parentSca);
            }
            
            // var matrix = TextureInstanceMath.TRS(pos, rot, sca, 0f); // TODO layer
            LocalToWorldLookup.GetRefRW(entity).ValueRW = new LocalToWorld { Value = matrix };
            // Ecb.SetComponent(index, entity, new URPMaterialPropertyBaseColor { Value = Clr[index] }); // TODO add clr
        }
    }
}