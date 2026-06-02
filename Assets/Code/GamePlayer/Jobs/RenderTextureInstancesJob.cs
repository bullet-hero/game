using BH.GamePlayer.Models.Groups;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Rendering;
using Unity.Transforms;

namespace BH.GamePlayer.Jobs
{
#if BH_USE_BURST
    [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
    public struct RenderTextureInstancesJob : IJobParallelFor
    {
        [ReadOnly] public int CurrentCount;
        [ReadOnly] public IdsFrameGroup IdsFrame;
        [ReadOnly] public InstancesFrameGroup InstancesFrame;
        [ReadOnly] public TextureInstancesFrameGroup TextureInstancesFrame;
        [ReadOnly] public NativeArray<Entity> Entities;
        
        [NativeDisableParallelForRestriction] public ComponentLookup<LocalToWorld> TransformLookup;
        [NativeDisableParallelForRestriction] public ComponentLookup<MaterialMeshInfo> MaterialMeshLookup;
        [NativeDisableParallelForRestriction] public ComponentLookup<URPMaterialPropertyBaseColor> ColorLookup;

        public void Execute(int textureIndex)
        {
            var entity = Entities[textureIndex];
            
            if (textureIndex >= CurrentCount) // set for inactive
            {
                MaterialMeshLookup.GetEnabledRefRW<MaterialMeshInfo>(entity).ValueRW = false;
                return;
            }
            
            var instanceIndex = IdsFrame.TextureIndex2Index[textureIndex];
            var visible = InstancesFrame.GlobalVisibleMasks[instanceIndex];
            
            if (!visible) // set for no visible
            {
                MaterialMeshLookup.GetEnabledRefRW<MaterialMeshInfo>(entity).ValueRW = false;
                return;
            }
            
            // it's only rendering, other calculations (collisions) take data from build arrays
            TransformLookup.GetRefRW(entity).ValueRW = new LocalToWorld
                { Value = InstancesFrame.GlobalTransforms[instanceIndex].GetRootMatrix() };
            
            MaterialMeshLookup.GetRefRW(entity).ValueRW = new MaterialMeshInfo 
                { Material = TextureInstancesFrame.MaterialIds[textureIndex], Mesh = -1, SubMesh = 0, };
            ColorLookup.GetRefRW(entity).ValueRW = new URPMaterialPropertyBaseColor
                { Value = TextureInstancesFrame.TexturesClr[textureIndex] };
            
            MaterialMeshLookup.GetEnabledRefRW<MaterialMeshInfo>(entity).ValueRW = true;
        }
    }
}