using System;
using BH.Services.Root.Services;
using BH.Shared.Logging;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.Rendering;

namespace Test
{
    public class TestRender : MonoBehaviour
    {
        public int EntityCount = 50;
        public Mesh Mesh;
        public Material Material;
        public Texture[] Textures;
        
        public const float ZCoefficient = -0.01f;
        
        public float2 SpeedRotate = new(0.1f, 0.5f);
        public float2 BorderX = new(-1, 1);
        public float2 BorderY = new(-1, 1);
        
        private World _world;
        
        private void Start()
        {
            Application.targetFrameRate = (int)math.round(Screen.currentResolution.refreshRateRatio.value);
            BHLogger.Log<SettingsApplier>($"Set target FPS: {Application.targetFrameRate}");
            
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
                BorderX = BorderX,
                BorderY = BorderY,
                SpeedRotate = SpeedRotate,
            };
            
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