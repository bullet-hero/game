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
        [NativeDisableParallelForRestriction] public ComponentLookup<LocalToWorld> TransformLookup;
        [NativeDisableParallelForRestriction] public ComponentLookup<MaterialMeshInfo> MaterialMeshLookup;
        [NativeDisableParallelForRestriction] public ComponentLookup<URPMaterialPropertyBaseColor> ColorLookup;
        
        public void Execute(int textureIndex)
        {
            var entity = Entities[textureIndex];
            var visible = TextureVisibles[textureIndex];
            
            if (!visible)
            {
                // TransformLookup.GetRefRW(entity).ValueRW = new LocalToWorld { Value = new float4x4() };
                MaterialMeshLookup.GetEnabledRefRW<MaterialMeshInfo>(entity).ValueRW = false;
                return;
            }

            // TransformLookup.GetRefRW(entity).ValueRW.Value = TextureMatrices[textureIndex];
            var seed = (uint)HashCode.Combine(TimeSeed, textureIndex);
            var random = new Random(seed);
            var transform = new RectTransform2D(random.NextFloat2(-4f, 4f),
                random.NextFloat(0f, math.PI2), random.NextFloat2(1f, 3f));
            TransformLookup.GetRefRW(entity).ValueRW.Value = transform.GetRootMatrix();
            
            MaterialMeshLookup.GetRefRW(entity).ValueRW.Material = MaterialIds[textureIndex];
            ColorLookup.GetRefRW(entity).ValueRW.Value = TexturesClr[textureIndex];
            
            MaterialMeshLookup.GetEnabledRefRW<MaterialMeshInfo>(entity).ValueRW = true;
        }
    }
}