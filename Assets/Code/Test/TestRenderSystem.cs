using BH.Shared;
using Jamarino.IntervalTree.Native;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Rendering;
using Unity.Transforms;
using UnityEngine;

namespace Test
{
    [BurstCompile]
    [DisableAutoCreation]
    public partial struct TestRenderSystem : ISystem
    {
        private float _speedRotate;
        private Vector2 _borderX, _borderY;
        private float _zCoefficient;

        private int _entityCount;
        private NativeArray<Entity> _entities;
        private NativeArray<float3> _pos;
        private NativeArray<quaternion> _rot;
        private NativeArray<float3> _sca;
        private NativeArray<float4> _clr;

        private FastNoise _noise;
        private ComponentLookup<Parent> _parentLookup;
        private ComponentLookup<LocalToWorld> _localToWorldLookup;
        

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<BeginSimulationEntityCommandBufferSystem.Singleton>();

            // Debug.Log($"OnCreate");
            var configQuery = SystemAPI.QueryBuilder().WithAll<TestRenderSettings>().Build();
            var configEntity = configQuery.GetSingletonEntity();
            var settings = state.EntityManager.GetComponentData<TestRenderSettings>(configEntity);

            _entityCount = settings.EntityCount;
            _speedRotate = settings.SpeedRotate;
            _zCoefficient = settings.ZCoefficient;
            _borderX = settings.BorderX;
            _borderY = settings.BorderY;

            _noise = new FastNoise(1337);
            OnInitialize(ref state, settings.Prototype);
            
            _localToWorldLookup = state.GetComponentLookup<LocalToWorld>();
            _parentLookup = state.GetComponentLookup<Parent>();
            // OnRender(ref state);
        }
        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Debug.Log($"OnUpdate");
            for (var index = 0; index < _entityCount; index++)
                _rot[index] = quaternion.RotateZ(_speedRotate * Time.time);

            OnRender(ref state);
        }
        [BurstCompile]
        public void OnDestroy(ref SystemState state)
        {
            if (_entities.IsCreated) _entities.Dispose();
            if (_pos.IsCreated) _pos.Dispose();
            if (_rot.IsCreated) _rot.Dispose();
            if (_sca.IsCreated) _sca.Dispose();
            if (_clr.IsCreated) _clr.Dispose();
        }
        
        private void OnRender(ref SystemState state)
        {
            var ecbSingleton = SystemAPI.GetSingleton<BeginSimulationEntityCommandBufferSystem.Singleton>();
            var ecb = ecbSingleton.CreateCommandBuffer(state.WorldUnmanaged);

            _localToWorldLookup.Update(ref state);
            _parentLookup.Update(ref state);
            // var entities = SystemAPI.QueryBuilder().WithAll<LocalToWorld>().Build().ToEntityArray(Allocator.TempJob);

            var rotateJob = new RenderJob
            {
                Entities = _entities,
                Pos = _pos,
                Rot = _rot,
                Sca = _sca,
                Clr = _clr,

                Ecb = ecb.AsParallelWriter(),
                ParentLookup = _parentLookup,
                LocalToWorldLookup = _localToWorldLookup,
            };

            state.Dependency = rotateJob.Schedule(_entityCount, 128, state.Dependency);
            state.Dependency.Complete();
        }
        
        private void OnInitialize(ref SystemState state, Entity prototype)
        {
            _entities = state.EntityManager.Instantiate(prototype, _entityCount, Allocator.Persistent);
            _pos = new NativeArray<float3>(_entityCount, Allocator.Persistent);
            _rot = new NativeArray<quaternion>(_entityCount, Allocator.Persistent);
            _sca = new NativeArray<float3>(_entityCount, Allocator.Persistent);
            _clr = new NativeArray<float4>(_entityCount, Allocator.Persistent);

            for (var index = 0; index < _entityCount; index++)
            {
                _pos[index] = GetPos(index);
                _rot[index] = quaternion.identity;
                _sca[index] = new float3(1f, 1f, 1f);
                _clr[index] = GetClr(index);
            }
        }
        private float3 GetPos(int index)
        {
            var lerpX = _noise.GetWhiteNoise(index, 0f, 0f) / 2f + 0.5f;
            var lerpY = _noise.GetWhiteNoise(0f, index, 0f) / 2f + 0.5f;
            var x = Mathf.LerpUnclamped(_borderX.x, _borderX.y, lerpX);
            var y = Mathf.LerpUnclamped(_borderY.x, _borderY.y, lerpY);
            var z = index * _zCoefficient; // test "orderInLayer" analog
            return new float3(x, y, z);
        }
        private float4 GetClr(int index)
        {
            var r = _noise.GetWhiteNoise(-index, 0f, 0f) / 2f + 0.5f;
            var g = _noise.GetWhiteNoise(0f, -index, 0f) / 2f + 0.5f;
            var b = _noise.GetWhiteNoise(0f, 0f, -index) / 2f + 0.5f;
            var a = _noise.GetWhiteNoise(0f, 0f, index) / 2f + 0.5f;
            return new float4(r, g, b, a);
        }

        [BurstCompile]
        [GenerateTestsForBurstCompatibility]
        public struct RenderJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<Entity> Entities;
            [ReadOnly] public NativeArray<float3> Pos;
            [ReadOnly] public NativeArray<quaternion> Rot;
            [ReadOnly] public NativeArray<float3> Sca;
            [ReadOnly] public NativeArray<float4> Clr;

            public EntityCommandBuffer.ParallelWriter Ecb;
            [ReadOnly] public ComponentLookup<Parent> ParentLookup;
            [ReadOnly] public ComponentLookup<LocalToWorld> LocalToWorldLookup;

            public void Execute(int index)
            {
                // for multiple parents, sorting by layers (0 - parents, 1 - children, 2 - grandchildren) is necessary.
                // Sorting every frame is not good, but every entity used as presentation,
                // therefore auto sorting will be used by default when instance data (pos, rot, sca, parents) is updated
                
                var entity = Entities[index];
                var trs = float4x4.TRS(Pos[index], Rot[index], Sca[index]);
                
                var parent = ParentLookup[entity];
                if (parent.Value != Entity.Null)
                {
                    var parentLocalToWorld = LocalToWorldLookup[parent.Value];
                    trs = math.mul(parentLocalToWorld.Value, trs); // order is important
                }
                
                Ecb.SetComponent(index, entity, new LocalToWorld { Value = trs });
                Ecb.SetComponent(index, entity, new URPMaterialPropertyBaseColor { Value = Clr[index] });
            }
        }
    }
}