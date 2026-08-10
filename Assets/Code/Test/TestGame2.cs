using BH.Shared;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Rendering;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.Rendering;

namespace Test
{
    public class TestGame2 : MonoBehaviour
    {
        public Mesh Mesh;
        public Material Material;
        public int EntityCount = 50;
        public Vector2 BorderX = new(-1, 1);
        public Vector2 BorderY = new(-1, 1);

        private NativeArray<Entity> _entities;
        private EntityCommandBuffer _ecb;
        
        private void Start()
        {
            var world = World.DefaultGameObjectInjectionWorld;
            var entityManager = world.EntityManager;

            _ecb = new EntityCommandBuffer(Allocator.TempJob);
            var desc = new RenderMeshDescription(ShadowCastingMode.Off, false);
            var renderMeshArray = new RenderMeshArray(new[] { Material }, new[] { Mesh });

            var prototype = entityManager.CreateEntity();
            RenderMeshUtility.AddComponents(prototype, entityManager, desc, renderMeshArray, 
                MaterialMeshInfo.FromRenderMeshArrayIndices(0, 0));
            entityManager.AddComponentData(prototype, new LocalToWorld());

            _entities = new NativeArray<Entity>(EntityCount, Allocator.Persistent);
            
            var spawnJob = new SpawnJob
            {
                Entities = _entities,
                Prototype = prototype,
                Ecb = _ecb.AsParallelWriter(),
                BorderX = BorderX,
                BorderY = BorderY,
                FastNoise = new FastNoise(1337),
            };

            var spawnHandle = spawnJob.Schedule(EntityCount, 128);
            spawnHandle.Complete();

            _ecb.Playback(entityManager);
            entityManager.DestroyEntity(prototype);
        }
        private void OnDestroy()
        {
            _entities.Dispose();
            _ecb.Dispose();
        }
        
#if BH_USE_BURST
        [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
        [GenerateTestsForBurstCompatibility]
        public struct SpawnJob : IJobParallelFor
        {
            public NativeArray<Entity> Entities;
            public Entity Prototype;
            public Vector2 BorderX, BorderY;
            public EntityCommandBuffer.ParallelWriter Ecb;
            public FastNoise FastNoise;

            public void Execute(int index)
            {
                // Clone the Prototype entity to create a new entity.
                var entity = Ecb.Instantiate(index, Prototype);
                Entities[index] = entity;
                
                // Prototype has all correct components up front, can use SetComponent to
                // set values unique to the newly created entity, such as the transform.
                Ecb.SetComponent(index, entity, new LocalToWorld { Value = ComputeTransform(index) });
            }

            public float4x4 ComputeTransform(int index)
            {
                var lerpX = FastNoise.GetWhiteNoise(index, 0f) / 2f + 0.5f;
                var lerpY = FastNoise.GetWhiteNoise(0f, index) / 2f + 0.5f;
                var x = Mathf.LerpUnclamped(BorderX.x, BorderX.y, lerpX);
                var y = Mathf.LerpUnclamped(BorderY.x, BorderY.y, lerpY);
                
                return float4x4.Translate(new float3(x, y, 0));
            }
        }
    }
}