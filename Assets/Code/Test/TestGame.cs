using BH.Core;
using BH.Core.Components;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.VFX;

namespace Test
{
    public class TestGame : MonoBehaviour
    {
        public int EntityCount = 50;
        public Mesh Mesh;
        public Material Material;
        public Texture[] Textures;
        
        public float ZCoefficient = 0.01f;
        
        public float SpeedRotate = 0.1f;
        public Vector2 BorderX = new(-1, 1);
        public Vector2 BorderY = new(-1, 1);
        
        private World _world;
        
        private void Start()
        {
            _world = World.DefaultGameObjectInjectionWorld;
            var entityManager = _world.EntityManager;

            // Register materials
            var entitiesGraphicsSystem = _world.GetOrCreateSystemManaged<EntitiesGraphicsSystem>();
            foreach (var texture in Textures)
            {
                var material = new Material(Material) { mainTexture = texture };
                var batchMaterialId = entitiesGraphicsSystem.RegisterMaterial(material);
                Debug.Log($"hashCode: {texture.GetHashCode()}, batchMaterialId: {batchMaterialId.value}");
            }
            
            // Shadows - only GameObjects, not supported in ECS, can be synchronized through Jobs
            // However, I won't use it because
            // 1. Too many passes (pass count = each light source * each caster)
            // 2. Mobile performance, too heavy for weak GPU chips
            // 3. GameObject usage, perfect conditions for complicated code
            // More features is good, but this feature is not ready for this game, I won't use it
            
            // Effects (has potential, but only predefined effects, can't create your effects for game)
            // _requestBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 1000, sizeof(float) * 8);
            // _visualEffect.SetGraphicsBuffer("Requests", _requestBuffer);
            // _visualEffect.Play();
            
            // Core logic
            var parentEntity = entityManager.CreateEntity();
            entityManager.AddComponentData(parentEntity, new LocalToWorld { Value = float4x4.identity });
            entityManager.AddComponentData(parentEntity, new Parent { Value = Entity.Null });
            var prototype = CreatePrototypeEntity(entityManager, parentEntity);
            
            var settings = new TestRenderSettings
            {
                EntityCount = EntityCount,
                Prototype = prototype,
                ZCoefficient = ZCoefficient,
                BorderX = BorderX,
                BorderY = BorderY,
                SpeedRotate = SpeedRotate,
            };
            
            // Debug.Log("OnInit");
            var configEntity = entityManager.CreateEntity();
            entityManager.AddComponentData(configEntity, settings);
            
            var renderSystemHandle = _world.CreateSystem<TestRenderSystem>();
            var simulationGroup = _world.GetExistingSystemManaged<SimulationSystemGroup>();
            simulationGroup.AddSystemToUpdateList(renderSystemHandle);
            
            entityManager.DestroyEntity(prototype);
        }

        private Entity CreatePrototypeEntity(EntityManager entityManager, Entity parentEntity)
        {
            var desc = new RenderMeshDescription(ShadowCastingMode.Off);
            var renderMeshArray = new RenderMeshArray(new[] { Material }, new[] { Mesh });

            // material change (material from registered batchMaterialId.value) (can't direct change texture)
            var materialMeshInfo = MaterialMeshInfo.FromRenderMeshArrayIndices(0, 0);

            var prototype = entityManager.CreateEntity();
            RenderMeshUtility.AddComponents(prototype, entityManager, desc, renderMeshArray, materialMeshInfo);

            entityManager.AddComponentData(prototype, new LocalToWorld { Value = float4x4.identity }); // pos, rot, sca
            entityManager.AddComponentData(prototype, new URPMaterialPropertyBaseColor { Value = new float4(1f, 1f, 1f, 1f) }); // clr
            entityManager.AddComponentData(prototype, new Parent { Value = parentEntity }); // parent
            entityManager.AddComponentData(prototype, new HierarchyLevel { Level = 1 }); // parent hierarchy
            entityManager.AddComponentData(prototype, new InstanceComponent()); // other
            
            // disable rendering, item is not visible
            // entityManager.SetComponentEnabled<MaterialMeshInfo>(prototype, false);
            
            return prototype;
        }
        
        /*private void InitRenderSystem(Entity prototype)
        {
            var ecb = new EntityCommandBuffer(Allocator.Temp);
        
            // Создаем сущность с компонентом настроек
            var renderEntity = ecb.CreateEntity();
            ecb.AddComponent(renderEntity, new TestRenderSystemSettings
            {
                
            });
        
            ecb.Playback(_world.EntityManager);
            ecb.Dispose();
        }*/
    }
}