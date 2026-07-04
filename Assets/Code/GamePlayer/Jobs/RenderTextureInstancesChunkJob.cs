using System;
using BH.Core.Models.Components;
using BH.Core.Utils;
using BH.Shared.Transforms;
using Unity.Burst.Intrinsics;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;
using Unity.Transforms;
using Random = Unity.Mathematics.Random;

namespace BH.GamePlayer.Jobs
{
#if BH_USE_BURST
    // [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
    public struct RenderTextureInstancesChunkJob : IJobChunk
    {
        [ReadOnly] public NativeArray<bool> TextureVisibles;
        [ReadOnly] public NativeArray<float4x4> TextureMatrices;
        [ReadOnly] public NativeArray<int> MaterialIds;
        [ReadOnly] public NativeArray<float4> TextureUVs;
        [ReadOnly] public NativeArray<float4x4> TextureColorMatrices;
        
        [ReadOnly] public ComponentTypeHandle<TextureInstanceIndexComponent> IndicesHandle;
        public ComponentTypeHandle<LocalToWorld> TransformsHandle;
        public ComponentTypeHandle<MaterialMeshInfo> MaterialsHandle;
        public ComponentTypeHandle<URPMaterialPropertyBaseMapUV> UVsHandle;
        public ComponentTypeHandle<URPMaterialPropertyBaseColor> ColorHandle;
        public ComponentTypeHandle<URPMaterialPropertyColorBL> ColorsBLHandle;
        public ComponentTypeHandle<URPMaterialPropertyColorBR> ColorsBRHandle;
        public ComponentTypeHandle<URPMaterialPropertyColorTL> ColorsTLHandle;
        public ComponentTypeHandle<URPMaterialPropertyColorTR> ColorsTRHandle;

        [ReadOnly] public int CurrentCount;
        [ReadOnly] public uint TimeSeed;
        
        private static readonly float4x4 Invisible = float4x4.Translate(new float3(0f, 0f, 1_000_000f));

        public void Execute(in ArchetypeChunk chunk, int unfilteredChunkIndex, bool useEnabledMask, in v128 chunkEnabledMask)
        {
            var indicesArray = chunk.GetNativeArray(ref IndicesHandle);
            var transformsArray = chunk.GetNativeArray(ref TransformsHandle);
            var materialsArray = chunk.GetNativeArray(ref MaterialsHandle);
            var uvsArray = chunk.GetNativeArray(ref UVsHandle);
            var colorArray = chunk.GetNativeArray(ref ColorHandle);
            var colorsBLArray = chunk.GetNativeArray(ref ColorsBLHandle);
            var colorsBRArray = chunk.GetNativeArray(ref ColorsBRHandle);
            var colorsTLArray = chunk.GetNativeArray(ref ColorsTLHandle);
            var colorsTRArray = chunk.GetNativeArray(ref ColorsTRHandle);
            
            for (var index = 0; index < chunk.Count; index++)
            {
                var textureIndex = indicesArray[index].Value;
                
                if (textureIndex >= CurrentCount || !TextureVisibles[textureIndex])
                {
                    transformsArray[index] = new LocalToWorld { Value = Invisible };
                    continue;
                }
                
                transformsArray[index] = new LocalToWorld { Value = TextureMatrices[textureIndex] };
                materialsArray[index] = new MaterialMeshInfo { Material = MaterialIds[textureIndex], Mesh = -1 };
                uvsArray[index] = ComponentUtils.CreateBaseMapUV(TextureUVs[textureIndex]);
                
                var colorMatrix = TextureColorMatrices[textureIndex];
                colorArray[index] = ComponentUtils.CreateBaseColor(colorMatrix.c0);
                colorsBLArray[index] = ComponentUtils.CreateColorBL(colorMatrix.c0);
                colorsBRArray[index] = ComponentUtils.CreateColorBR(colorMatrix.c1);
                colorsTLArray[index] = ComponentUtils.CreateColorTL(colorMatrix.c2);
                colorsTRArray[index] = ComponentUtils.CreateColorTR(colorMatrix.c3);
            }
        }
    }
}