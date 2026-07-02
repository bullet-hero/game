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
        [ReadOnly] public NativeArray<float4> TextureColorsA;
        [ReadOnly] public NativeArray<float4> TextureColorsB;
        
        [ReadOnly] public ComponentTypeHandle<TextureInstanceIndexComponent> IndicesHandle;
        public ComponentTypeHandle<LocalToWorld> TransformsHandle;
        public ComponentTypeHandle<MaterialMeshInfo> MaterialsHandle;
        public ComponentTypeHandle<URPMaterialPropertyBaseMapST> UVsHandle;
        public ComponentTypeHandle<URPMaterialPropertyGradientColorA> ColorsAHandle;
        public ComponentTypeHandle<URPMaterialPropertyGradientColorB> ColorsBHandle;

        [ReadOnly] public int CurrentCount;
        [ReadOnly] public uint TimeSeed;
        
        private static readonly float4x4 Invisible = float4x4.Translate(new float3(0f, 0f, 1_000_000f));

        public void Execute(in ArchetypeChunk chunk, int unfilteredChunkIndex, bool useEnabledMask, in v128 chunkEnabledMask)
        {
            var indicesArray = chunk.GetNativeArray(ref IndicesHandle);
            var transformsArray = chunk.GetNativeArray(ref TransformsHandle);
            var materialsArray = chunk.GetNativeArray(ref MaterialsHandle);
            var uvsHandle = chunk.GetNativeArray(ref UVsHandle);
            var colorsAArray = chunk.GetNativeArray(ref ColorsAHandle);
            var colorsBArray = chunk.GetNativeArray(ref ColorsBHandle);
            
            for (var index = 0; index < chunk.Count; index++)
            {
                var textureIndex = indicesArray[index].Value;
                
                if (textureIndex >= CurrentCount || !TextureVisibles[textureIndex])
                {
                    transformsArray[index] = new LocalToWorld { Value = Invisible };
                    continue;
                }
                
                transformsArray[index] = new LocalToWorld { Value = TextureMatrices[textureIndex] };
                /*var random = new Random(math.hash(new uint2(TimeSeed, (uint)textureIndex)));
                var transform = new RectTransform2D(random.NextFloat2(-4f, 4f),
                    random.NextFloat(0f, math.PI2), random.NextFloat2(1f, 3f));
                transformsArray[index] = new LocalToWorld { Value = transform.GetRootMatrix() };*/
                
                materialsArray[index] = new MaterialMeshInfo { Material = MaterialIds[textureIndex], Mesh = -1 };
                uvsHandle[index] = ComponentUtils.CreateBaseMapST(TextureUVs[textureIndex]);
                colorsAArray[index] = ComponentUtils.CreateGradientColorA(TextureColorsA[textureIndex]);
                colorsBArray[index] = ComponentUtils.CreateGradientColorB(TextureColorsB[textureIndex]);
            }
        }
    }
}