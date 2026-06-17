using BH.GamePlayer.Models.Groups;
using Unity.Collections;
using Unity.Entities;
using Unity.Rendering;
using Unity.Transforms;

namespace BH.GamePlayer.Jobs
{
#if BH_USE_BURST
    [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
    public partial struct RenderTextureInstancesEntityJob : IJobEntity
    {
        [ReadOnly] public int CurrentCount;
        [ReadOnly] public IdsFrameGroup IdsFrame;
        [ReadOnly] public InstancesFrameGroup InstancesFrame;
        [ReadOnly] public TextureInstancesFrameGroup TextureInstancesFrame;
        
        private void Execute(
            in TextureInstanceIndexComponent indexComponent,
            ref LocalToWorld localToWorld,
            ref MaterialMeshInfo materialMesh,
            ref URPMaterialPropertyBaseColor color,
            EnabledRefRW<MaterialMeshInfo> materialEnabled)
        {
            var textureIndex = indexComponent.Value;
            var instanceIndex = IdsFrame.TextureIndex2Index[textureIndex];
            var visible = InstancesFrame.GlobalVisibleMasks[instanceIndex];
            if (!visible)
            {
                materialEnabled.ValueRW = false;
                return;
            }
            
            localToWorld = new LocalToWorld
            {
                Value = InstancesFrame.GlobalTransforms[instanceIndex].GetRootMatrix()
            };
            materialMesh = new MaterialMeshInfo
            {
                Material = TextureInstancesFrame.MaterialIds[textureIndex],
                Mesh = -1,
                SubMesh = 0
            };
            color = new URPMaterialPropertyBaseColor
            {
                Value = TextureInstancesFrame.TexturesClr[textureIndex]
            };
            
            materialEnabled.ValueRW = true;
        }
    }
}