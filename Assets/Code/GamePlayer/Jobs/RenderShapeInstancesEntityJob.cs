using System;
using BH.Core.Models.Components;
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
    public partial struct RenderShapeInstancesEntityJob : IJobEntity
    {
        [ReadOnly] public NativeArray<bool> ShapeVisibles;
        [ReadOnly] public NativeArray<float4x4> ShapeMatrices;
        [ReadOnly] public NativeArray<int> MaterialIds;
        [ReadOnly] public NativeArray<float4> ShapesClr;
        
        [ReadOnly] public uint TimeSeed;
        
        private void Execute(
            in ShapeInstanceIndexComponent indexComponent,
            ref LocalToWorld localToWorld,
            ref MaterialMeshInfo materialMesh,
            ref URPMaterialPropertyBaseColor color,
            EnabledRefRW<MaterialMeshInfo> materialEnabled)
        {
            var shapeIndex = indexComponent.Value;
            var visible = ShapeVisibles[shapeIndex];
            
            if (!visible)
            {
                materialEnabled.ValueRW = false;
                return;
            }

            // v1
            localToWorld.Value = ShapeMatrices[shapeIndex];
            
            // v2
            /*var seed = (uint)HashCode.Combine(TimeSeed, shapeIndex);
            var random = new Random(seed);
            var transform = new RectTransform2D(random.NextFloat2(-4f, 4f),
                random.NextFloat(0f, math.PI2), random.NextFloat2(1f, 3f));
            localToWorld.Value = transform.GetRootMatrix();*/
            
            materialMesh.Material = MaterialIds[shapeIndex];
            // materialMesh.Material = 4;
            
            color.Value = ShapesClr[shapeIndex];
            // color.Value = new float4(1f, 1f, 1f, 0.005f);
            
            materialEnabled.ValueRW = true;
        }
    }
}