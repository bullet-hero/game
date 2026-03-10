using BH.Core;
using BH.Core.Components;
using Unity.Collections;
using Unity.Entities;
using Unity.Rendering;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.Rendering;

namespace Test
{
    public class TestGame : MonoBehaviour
    {
        public int EntityCount = 50;
        public Mesh Mesh;
        public Material Material;
        
        public float ZCoefficient = 0.01f;
        
        public float SpeedRotate = 0.1f;
        public Vector2 BorderX = new(-1, 1);
        public Vector2 BorderY = new(-1, 1);
        
        private World _world;
        
        private void Start()
        {
            _world = World.DefaultGameObjectInjectionWorld;
            var entityManager = _world.EntityManager;

            var prototype = CreatePrototypeEntity(entityManager);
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

        private Entity CreatePrototypeEntity(EntityManager entityManager)
        {
            var desc = new RenderMeshDescription(ShadowCastingMode.Off);
            var renderMeshArray = new RenderMeshArray(new[] { Material }, new[] { Mesh });

            var prototype = entityManager.CreateEntity();
            RenderMeshUtility.AddComponents(prototype, entityManager, desc, renderMeshArray, 
                MaterialMeshInfo.FromRenderMeshArrayIndices(0, 0));
            
            entityManager.AddComponentData(prototype, new LocalToWorld()); // pos, rot, sca
            entityManager.AddComponentData(prototype, new URPMaterialPropertyBaseColor()); // clr
            entityManager.AddComponentData(prototype, new InstanceComponent()); // other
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