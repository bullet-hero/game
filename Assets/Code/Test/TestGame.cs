using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Rendering;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.Rendering;
using Utils;

namespace Test
{
    public class TestGame : MonoBehaviour
    {
        public Mesh Mesh;
        public Material Material;
        public int EntityCount = 50;
        public float SpeedRotate = 1f;
        public Vector2 BorderX = new(-1, 1);
        public Vector2 BorderY = new(-1, 1);

        private NativeArray<Entity> _entities;
        private NativeArray<float3> _pos;
        private NativeArray<quaternion> _rot;
        private NativeArray<float3> _sca;
        private NativeArray<float4> _clr;
        
        private void Start()
        {
            var world = World.DefaultGameObjectInjectionWorld;
            var entityManager = world.EntityManager;
            var ecb = new EntityCommandBuffer(Allocator.TempJob);
            
            var desc = new RenderMeshDescription(ShadowCastingMode.Off);
            var renderMeshArray = new RenderMeshArray(new[] { Material }, new[] { Mesh });

            var prototype = entityManager.CreateEntity();
            RenderMeshUtility.AddComponents(prototype, entityManager, desc, renderMeshArray, 
                MaterialMeshInfo.FromRenderMeshArrayIndices(0, 0));
            entityManager.AddComponentData(prototype, new LocalToWorld());

            _entities = new NativeArray<Entity>(EntityCount, Allocator.Persistent);
            _pos = new NativeArray<float3>(EntityCount, Allocator.Persistent);
            _rot = new NativeArray<quaternion>(EntityCount, Allocator.Persistent);
            _sca = new NativeArray<float3>(EntityCount, Allocator.Persistent);
            _clr = new NativeArray<float4>(EntityCount, Allocator.Persistent);
            
            var spawnJob = new SpawnJob
            {
                Entities = _entities,
                Pos = _pos,
                Rot = _rot,
                Sca = _sca,
                Clr = _clr,
                
                Prototype = prototype,
                Ecb = ecb.AsParallelWriter(),
                BorderX = BorderX,
                BorderY = BorderY,
                FastNoise = new FastNoise(1337),
            };

            var spawnHandle = spawnJob.Schedule(EntityCount, 128);
            spawnHandle.Complete();

            ecb.Playback(entityManager);
            ecb.Dispose();
            entityManager.DestroyEntity(prototype);
        }
        private void Update3()
        {
            var world = World.DefaultGameObjectInjectionWorld;
            var entityManager = world.EntityManager;
            
            for (var i = 0; i < EntityCount; i++)
            {
                var entity = _entities[i];
                
                _rot[i] = quaternion.RotateZ(SpeedRotate * Time.time);
                
                var trs = float4x4.TRS(_pos[i], _rot[i], _sca[i]);
                entityManager.SetComponentData(entity, new LocalToWorld { Value = trs });
            }
        }
        private void Update2()
        {
            var world = World.DefaultGameObjectInjectionWorld;
            var entityManager = world.EntityManager;
            var ecb = new EntityCommandBuffer(Allocator.TempJob);
            
            var rotateJob = new RenderJob
            {
                Entities = _entities,
                Pos = _pos,
                Rot = _rot,
                Sca = _sca,
                Clr = _clr,
                
                Ecb = ecb.AsParallelWriter(),
                SpeedRotate = SpeedRotate,
                Time = Time.time,
            };

            var spawnHandle = rotateJob.Schedule(EntityCount, 128);
            spawnHandle.Complete();
            
            ecb.Playback(entityManager);
            ecb.Dispose();
        }
        private void OnDestroy()
        {
            if (_entities.IsCreated) _entities.Dispose();
            if (_pos.IsCreated) _pos.Dispose();
            if (_rot.IsCreated) _rot.Dispose();
            if (_sca.IsCreated) _sca.Dispose();
            if (_clr.IsCreated) _clr.Dispose();
        }
        
        [GenerateTestsForBurstCompatibility]
        public struct SpawnJob : IJobParallelFor
        {
            public NativeArray<Entity> Entities;
            public NativeArray<float3> Pos;
            public NativeArray<quaternion> Rot;
            public NativeArray<float3> Sca;
            public NativeArray<float4> Clr;
            
            public Entity Prototype;
            public Vector2 BorderX, BorderY;
            public EntityCommandBuffer.ParallelWriter Ecb;
            public FastNoise FastNoise;

            public void Execute(int index)
            {
                var entity = Ecb.Instantiate(index, Prototype);
                Entities[index] = entity;
                Pos[index] = GetPos(index);
                Rot[index] = quaternion.identity;
                Sca[index] = new float3(1f, 1f, 1f);
                Clr[index] = new float4(1f, 1f, 1f, 1f);
                
                var trs = float4x4.TRS(Pos[index], Rot[index], Sca[index]);
                Ecb.SetComponent(index, entity, new LocalToWorld { Value = trs });
            }

            public float3 GetPos(int index)
            {
                var lerpX = FastNoise.GetWhiteNoise(index, 0f) / 2f + 0.5f;
                var lerpY = FastNoise.GetWhiteNoise(0f, index) / 2f + 0.5f;
                var x = Mathf.LerpUnclamped(BorderX.x, BorderX.y, lerpX);
                var y = Mathf.LerpUnclamped(BorderY.x, BorderY.y, lerpY);
                
                return new float3(x, y, 0);
            }
        }
        
        [GenerateTestsForBurstCompatibility]
        public struct RenderJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<Entity> Entities;
            [ReadOnly] public NativeArray<float3> Pos;
            public NativeArray<quaternion> Rot;
            [ReadOnly] public NativeArray<float3> Sca;
            [ReadOnly] public NativeArray<float4> Clr;
            public EntityCommandBuffer.ParallelWriter Ecb;
            [ReadOnly] public float SpeedRotate, Time;

            public void Execute(int index)
            {
                Rot[index] = quaternion.RotateZ(SpeedRotate * Time);
                
                var entity = Entities[index];
                var value = float4x4.TRS(Pos[index], Rot[index], Sca[index]);
                Ecb.SetComponent(index, entity, new LocalToWorld { Value = value });
            }
        }
    }
}