using BH.Shared.Transforms;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;
using Unity.Transforms;

namespace BH.GamePlayer.Jobs
{
#if BH_USE_BURST
    [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
    public partial struct RenderTextureInstancesEntityJob : IJobEntity
    {
        [ReadOnly] public NativeArray<int> TextureIndex2Index;
        [ReadOnly] public NativeArray<bool> GlobalVisibleMasks;
        [ReadOnly] public NativeArray<RectTransform2D> GlobalTransforms;
        [ReadOnly] public NativeArray<int> MaterialIds;
        [ReadOnly] public NativeArray<float4> TexturesClr;
        
        private void Execute(
            in TextureInstanceIndexComponent indexComponent,
            ref LocalToWorld localToWorld,
            ref MaterialMeshInfo materialMesh,
            ref URPMaterialPropertyBaseColor color,
            EnabledRefRW<MaterialMeshInfo> materialEnabled)
        {
            var textureIndex = indexComponent.Value;
            var instanceIndex = TextureIndex2Index[textureIndex];
            var visible = GlobalVisibleMasks[instanceIndex];
            
            if (!visible)
            {
                materialEnabled.ValueRW = false;
                return;
            }
            
            localToWorld = new LocalToWorld
            {
                Value = GlobalTransforms[instanceIndex].GetRootMatrix()
            };
            materialMesh = new MaterialMeshInfo
            {
                Material = MaterialIds[textureIndex],
                Mesh = -1,
                SubMesh = 0
            };
            color = new URPMaterialPropertyBaseColor
            {
                Value = TexturesClr[textureIndex]
            };
            
            materialEnabled.ValueRW = true;
        }
    }
}