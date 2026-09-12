using System;
using BH.SDK;
using BH.Shared;
using BH.SDK.Transforms;
using BH.Shared.Utils;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Rendering;
using Unity.Transforms;
using UnityEngine;
using Random = Unity.Mathematics.Random;

namespace Test
{
    [BurstCompile]
    [DisableAutoCreation]
    public partial struct TestRenderSystem : ISystem
    {
        private float2 _speedRotate;
        private float2 _borderX, _borderY;

        private int _entityCount;
        private NativeArray<Entity> _entities;
        private NativeArray<RectTransform2D> _transforms;
        private NativeArray<float4> _clr;
        private NativeArray<float> _speeds;

        private FastNoise _noise;
        
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<BeginSimulationEntityCommandBufferSystem.Singleton>();

            // Debug.Log($"OnCreate");
            var configQuery = SystemAPI.QueryBuilder().WithAll<TestRenderSettings>().Build();
            var configEntity = configQuery.GetSingletonEntity();
            var settings = state.EntityManager.GetComponentData<TestRenderSettings>(configEntity);

            _entityCount = settings.EntityCount;
            _speedRotate = settings.SpeedRotate;
            _borderX = settings.BorderX;
            _borderY = settings.BorderY;

            _noise = new FastNoise(1337);
            OnInitialize(ref state, settings.Prototype);
        }
        public void OnUpdate(ref SystemState state)
        {
            // Debug.Log($"OnUpdate");
            for (var index = 0; index < _entityCount; index++)
            {
                var transform = _transforms[index];
                transform.rotation = _speeds[index] * Time.time;
                _transforms[index] = transform;
            }

            // OnRender(ref state);
        }
        public void OnDestroy(ref SystemState state)
        {
            if (_entities.IsCreated) _entities.Dispose();
            if (_transforms.IsCreated) _transforms.Dispose();
            if (_clr.IsCreated) _clr.Dispose();
            if (_speeds.IsCreated) _speeds.Dispose();
        }
        
        private void OnRender(ref SystemState state)
        {
            var ecbSingleton = SystemAPI.GetSingleton<BeginSimulationEntityCommandBufferSystem.Singleton>();
            var ecb = ecbSingleton.CreateCommandBuffer(state.WorldUnmanaged);

            var rotateJob = new RenderJob
            {
                Entities = _entities,
                Transforms = _transforms,
                Clr = _clr,
                
                Ecb = ecb.AsParallelWriter(),
                TimeSeed = (uint)DateTime.Now.Millisecond,
            };
            
            state.Dependency = rotateJob.Schedule(_entityCount, 128, state.Dependency);
            // state.Dependency.Complete();
        }
        
        private void OnInitialize(ref SystemState state, Entity prototype)
        {
            _entities = state.EntityManager.Instantiate(prototype, _entityCount, Allocator.Persistent);
            _transforms = new NativeArray<RectTransform2D>(_entityCount, Allocator.Persistent);
            _clr = new NativeArray<float4>(_entityCount, Allocator.Persistent);
            _speeds = new NativeArray<float>(_entityCount, Allocator.Persistent);

            var ecb = new EntityCommandBuffer(Allocator.Temp);
            for (var index = 0; index < _entityCount; index++)
            {
                _transforms[index] = new RectTransform2D(GetPos(index))
                {
                    layer = index * TestRender.ZCoefficient, // test "orderInLayer" analog
                };
                _clr[index] = GetClr(index);
                _speeds[index] = BHMath.Remap(_noise.GetWhiteNoise(index, index, 0f),
                    -1f, 1f, _speedRotate.x, _speedRotate.y);
                
                ecb.SetComponent(_entities[index], new LocalToWorld { Value = _transforms[index].GetRootMatrix() });
                ecb.SetComponent(_entities[index], new URPMaterialPropertyBaseColor { Value = _clr[index] });
            }

            ecb.Playback(state.EntityManager);
            ecb.Dispose();
        }
        private float2 GetPos(int index)
        {
            var lerpX = BHMath.Remap_m11_01(_noise.GetWhiteNoise(index, 0f, 0f));
            var lerpY = BHMath.Remap_m11_01(_noise.GetWhiteNoise(0f, index, 0f));
            var x = Mathf.LerpUnclamped(_borderX.x, _borderX.y, lerpX);
            var y = Mathf.LerpUnclamped(_borderY.x, _borderY.y, lerpY);
            return new float2(x, y);
        }
        private float4 GetClr(int index)
        {
            var r = BHMath.Remap_m11_01(_noise.GetWhiteNoise(-index, 0f, 0f));
            var g = BHMath.Remap_m11_01(_noise.GetWhiteNoise(0f, -index, 0f));
            var b = BHMath.Remap_m11_01(_noise.GetWhiteNoise(0f, 0f, -index));
            var a = BHMath.Remap_m11_01(_noise.GetWhiteNoise(0f, 0f, index));
            return new float4(r, g, b, a);
        }

#if BH_USE_BURST
        [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
        [GenerateTestsForBurstCompatibility]
        public struct RenderJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<Entity> Entities;
            [ReadOnly] public NativeArray<RectTransform2D> Transforms;
            [ReadOnly] public NativeArray<float4> Clr;

            public EntityCommandBuffer.ParallelWriter Ecb;
            [ReadOnly] public uint TimeSeed;

            public void Execute(int index)
            {
                var entity = Entities[index];
                // var trs = float4x4.Translate(Transforms[index].Position3D);
                
                // v1 - 15 ms
                // var trs = Transforms[index].GetRootMatrix();
                
                // v2 - 130 ms
                var transform = new RectTransform2D()
                {
                    // position = random.NextFloat2(-4f, 4f),
                    position = defaults.position,
                    
                    layer = index * TestRender.ZCoefficient,
                    // layer = defaults.layer,
                    
                    // rotation = random.NextFloat(0f, math.PI2),
                    rotation = TimeSeed + index,
                    // rotation = defaults.rotation,
                    
                    scale = defaults.scale,
                    
                    // size = random.NextFloat2(1f, 3f),
                    size = TransformDefaults.Size,
                    
                    anchorMin = defaults.anchor_min,
                    anchorMax = defaults.anchor_max,
                    pivot = defaults.pivot,
                };
                var trs = transform.GetRootMatrix();
                
                // active on both v1 and v2
                Ecb.SetComponent(index, entity, new LocalToWorld { Value = trs });
                Ecb.SetComponent(index, entity, new URPMaterialPropertyBaseColor { Value = Clr[index] });
                Ecb.SetComponent(index, entity, new MaterialMeshInfo { Material = -1, Mesh = -1 });
            }
        }
    }
}