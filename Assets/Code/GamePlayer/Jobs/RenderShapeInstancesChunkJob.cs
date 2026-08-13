using System;
using BH.Core.Models.Components;
using BH.GamePlayer.Models;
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
    [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
    public struct RenderShapeInstancesChunkJob : IJobChunk
    {
        [ReadOnly] public NativeArray<bool> ShapeVisibles;
        [ReadOnly] public NativeArray<float4x4> ShapeMatrices;
        [ReadOnly] public NativeArray<int> MaterialIds;
        [ReadOnly] public NativeArray<int> MeshIds;
        [ReadOnly] public NativeArray<float4> ShapeUVs;
        [ReadOnly] public NativeArray<float4x4> ShapeColorMatrices;
        
        [ReadOnly] public ComponentTypeHandle<ShapeInstanceIndexComponent> IndicesHandle;
        public ComponentTypeHandle<LocalToWorld> TransformsHandle;
        public ComponentTypeHandle<MaterialMeshInfo> MaterialsHandle;
        public ComponentTypeHandle<URPMaterialPropertyBaseMapUV> UVsHandle;
        public ComponentTypeHandle<URPMaterialPropertyColorBL> ColorsBLHandle;
        public ComponentTypeHandle<URPMaterialPropertyColorBR> ColorsBRHandle;
        public ComponentTypeHandle<URPMaterialPropertyColorTL> ColorsTLHandle;
        public ComponentTypeHandle<URPMaterialPropertyColorTR> ColorsTRHandle;

        // Was a single [0, CurrentCount) bound. The two shape pools now sit at opposite ends of
        // one index space, so "is this slot live" is a range test, not a comparison - a plain
        // upper bound would blank every transparent entity every frame.
        [ReadOnly] public ShapeIndexSpace ShapeSpace;
        [ReadOnly] public uint TimeSeed;
        
        private static readonly float4x4 Invisible = float4x4.Translate(new float3(0f, 0f, 1_000_000f));

        public void Execute(in ArchetypeChunk chunk, int unfilteredChunkIndex, bool useEnabledMask, in v128 chunkEnabledMask)
        {
            var indicesArray = chunk.GetNativeArray(ref IndicesHandle);
            var transformsArray = chunk.GetNativeArray(ref TransformsHandle);
            var materialsArray = chunk.GetNativeArray(ref MaterialsHandle);
            var uvsArray = chunk.GetNativeArray(ref UVsHandle);
            var colorsBLArray = chunk.GetNativeArray(ref ColorsBLHandle);
            var colorsBRArray = chunk.GetNativeArray(ref ColorsBRHandle);
            var colorsTLArray = chunk.GetNativeArray(ref ColorsTLHandle);
            var colorsTRArray = chunk.GetNativeArray(ref ColorsTRHandle);
            
            for (var index = 0; index < chunk.Count; index++)
            {
                var shapeIndex = indicesArray[index].Value;
                
                if (!ShapeSpace.IsLive(shapeIndex) || !ShapeVisibles[shapeIndex] || !IsDrawable(shapeIndex))
                {
                    transformsArray[index] = new LocalToWorld { Value = Invisible };
                    continue;
                }

                transformsArray[index] = new LocalToWorld { Value = ShapeMatrices[shapeIndex] };
                // Mesh was hardcoded to -1, which decodes to RenderMeshArray.Meshes[0] - the shared
                // quad, for every object in the game. A POSITIVE value is a runtime BatchMeshID
                // instead, exactly symmetric with how Material has always worked here.
                materialsArray[index] = new MaterialMeshInfo
                {
                    Material = MaterialIds[shapeIndex],
                    Mesh = MeshIds[shapeIndex],
                };
                uvsArray[index] = ComponentUtils.CreateBaseMapUV(ShapeUVs[shapeIndex]);
                
                var colorMatrix = ShapeColorMatrices[shapeIndex];
                colorsBLArray[index] = ComponentUtils.CreateColorBL(colorMatrix.c0);
                colorsBRArray[index] = ComponentUtils.CreateColorBR(colorMatrix.c1);
                colorsTLArray[index] = ComponentUtils.CreateColorTL(colorMatrix.c2);
                colorsTRArray[index] = ComponentUtils.CreateColorTR(colorMatrix.c3);
            }
        }
        
        /// <summary> Is this slot's data something a draw call can survive? </summary>
        private bool IsDrawable(int shapeIndex)
        {
            if (MaterialIds[shapeIndex] <= 0 || MeshIds[shapeIndex] <= 0) return false;

            var matrix = ShapeMatrices[shapeIndex];
            return math.all(math.isfinite(matrix.c0)) && math.all(math.isfinite(matrix.c1))
                && math.all(math.isfinite(matrix.c2)) && math.all(math.isfinite(matrix.c3));
        }
    }
}