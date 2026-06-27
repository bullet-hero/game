using System;
using BH.Shared;
using BH.Shared.Transforms;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;
using Unity.Transforms;
using Random = Unity.Mathematics.Random;

namespace BH.GamePlayer.Jobs
{
#if BH_USE_BURST
    [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
    public partial struct RenderTextureInstancesEntityJob : IJobEntity
    {
        [ReadOnly] public NativeArray<bool> TextureVisibles;
        [ReadOnly] public NativeArray<float4x4> TextureMatrices;
        [ReadOnly] public NativeArray<int> MaterialIds;
        [ReadOnly] public NativeArray<float4> TexturesClr;
        
        [ReadOnly] public uint TimeSeed;
        
        // TODO causes huge performance spikes
        
        private void Execute(
            in TextureInstanceIndexComponent indexComponent,
            ref LocalToWorld localToWorld,
            ref MaterialMeshInfo materialMesh,
            ref URPMaterialPropertyBaseColor color,
            EnabledRefRW<MaterialMeshInfo> materialEnabled)
        {
            var textureIndex = indexComponent.Value;
            var visible = TextureVisibles[textureIndex];
            
            if (!visible)
            {
                materialEnabled.ValueRW = false;
                return;
            }

            // v1
            localToWorld.Value = TextureMatrices[textureIndex];
            
            // v2
            /*var seed = (uint)HashCode.Combine(TimeSeed, textureIndex);
            var random = new Random(seed);
            var transform = new RectTransform2D(random.NextFloat2(-4f, 4f),
                random.NextFloat(0f, math.PI2), random.NextFloat2(1f, 3f));
            localToWorld.Value = transform.GetRootMatrix();*/
            
            materialMesh.Material = MaterialIds[textureIndex];
            // materialMesh.Material = 4;
            
            color.Value = TexturesClr[textureIndex];
            // color.Value = new float4(1f, 1f, 1f, 0.005f);
            
            materialEnabled.ValueRW = true;
        }
    }
}