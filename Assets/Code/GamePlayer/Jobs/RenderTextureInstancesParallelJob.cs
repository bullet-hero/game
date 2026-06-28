using System;
using BH.Shared.Transforms;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Rendering;
using Unity.Transforms;
using Random = Unity.Mathematics.Random;

namespace BH.GamePlayer.Jobs
{
#if BH_USE_BURST
    [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
    public struct RenderTextureInstancesParallelJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<bool> TextureVisibles;
        [ReadOnly] public NativeArray<float4x4> TextureMatrices;
        [ReadOnly] public NativeArray<int> MaterialIds;
        [ReadOnly] public NativeArray<float4> TexturesClr;
        
        [ReadOnly] public uint TimeSeed;
        [ReadOnly] public NativeArray<Entity> Entities;
        public EntityCommandBuffer.ParallelWriter Ecb;

        private static readonly float4x4 Invisible = float4x4.Translate(new float3(0f, 0f, 1_000_000f));
        
        public void Execute(int textureIndex)
        {
            var entity = Entities[textureIndex];
            var visible = TextureVisibles[textureIndex];
            
            if (!visible)
            {
                // Ecb.SetComponentEnabled<MaterialMeshInfo>(textureIndex, entity, false);
                Ecb.SetComponent(textureIndex, entity, new LocalToWorld { Value = Invisible });
                return;
            }

            // v1 - 100 ms
            Ecb.SetComponent(textureIndex, entity, new LocalToWorld { Value = TextureMatrices[textureIndex] });
            
            // v2 - 30 ms
            /*var random = new Random((uint)HashCode.Combine(TimeSeed, textureIndex));
            var transform = new RectTransform2D(random.NextFloat2(-4f, 4f),
                random.NextFloat(0f, math.PI2), random.NextFloat2(1f, 3f));
            Ecb.SetComponent(textureIndex, entity, new LocalToWorld { Value = transform.GetRootMatrix() });*/
            
            Ecb.SetComponent(textureIndex, entity, new MaterialMeshInfo { Material = MaterialIds[textureIndex], Mesh = -1 });
            
            Ecb.SetComponent(textureIndex, entity, new URPMaterialPropertyBaseColor { Value = TexturesClr[textureIndex] });
            // Ecb.SetComponent(textureIndex, entity, new URPMaterialPropertyBaseColor { Value = new float4(1f, 1f, 1f, 0.01f) });
            
            // Ecb.SetComponentEnabled<MaterialMeshInfo>(textureIndex, entity, true);
        }
    }
}