using System;
using BH.Player.Systems;
using BH.Shared;
using Core.Components;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.Rendering;

namespace BH.Player.Controllers
{
    public class TextureInstanceController : IDisposable
    {
        private readonly int _entityCount;
        private readonly World _world;
        private EntityManager _entityManager;
        private NativeArray<Entity> _entities;
        private Entity _parentEntity;

        // TODO add support for several textures (create materials from textures, build-in and custom)
        private readonly Material[] _renderMaterials;
        private readonly Mesh[] _renderMeshes;
        private SystemHandle _systemHandle;
        
        private int _activeEntityCount;

        public TextureInstanceController(LevelPlayerSettings settings, LevelPlayerData data)
        {
            _entityCount = settings.MaxInstances;
            _world = World.DefaultGameObjectInjectionWorld;
            _entityManager = _world.EntityManager;
            
            _renderMaterials = new[] { settings.TextureMaterial };
            _renderMeshes = new[] { settings.TextureMesh };
            _systemHandle = _world.CreateSystem<RenderTextureInstancesSystem>();
            
            CreateEntities();
            
            ref var system = ref _world.Unmanaged.GetUnsafeSystemRef<RenderTextureInstancesSystem>(_systemHandle);
            system.Init(data, _entities);
        }
        public void Dispose()
        {
            _world.DestroySystem(_systemHandle);
            
            _entityManager.DestroyEntity(_entities);
            _entityManager.DestroyEntity(_parentEntity);
            
            _entities.Dispose();
        }

        public void Simulate(LevelPlayerData data)
        {
            ref var system = ref _world.Unmanaged.GetUnsafeSystemRef<RenderTextureInstancesSystem>(_systemHandle);
            system.SetEntitiesActive(data.FrameCount);
            _systemHandle.Update(_world.Unmanaged);
        }

        private void CreateEntities()
        {
            _parentEntity = CreateParentEntity();
            var prototypeEntity = CreatePrototypeEntity();
            _entities = _entityManager.Instantiate(prototypeEntity, _entityCount, Allocator.Persistent);
            _entityManager.DestroyEntity(prototypeEntity);
        }
        private Entity CreateParentEntity()
        {
            var parentEntity = _entityManager.CreateEntity();
            _entityManager.AddComponentData(parentEntity, new LocalToWorld { Value = float4x4.identity });
            _entityManager.AddComponentData(parentEntity, new Parent { Value = Entity.Null });
            return parentEntity;
        }
        private Entity CreatePrototypeEntity()
        {
            var desc = new RenderMeshDescription(ShadowCastingMode.Off);
            var renderMeshArray = new RenderMeshArray(_renderMaterials, _renderMeshes);

            // material change (material from registered batchMaterialId.value) (can't direct change texture)
            var materialMeshInfo = MaterialMeshInfo.FromRenderMeshArrayIndices(0, 0);

            var prototypeEntity = _entityManager.CreateEntity();
            
            RenderMeshUtility.AddComponents(prototypeEntity, _entityManager, desc, renderMeshArray, materialMeshInfo);
            _entityManager.AddComponentData(prototypeEntity, new LocalToWorld { Value = float4x4.identity }); // pos, rot, sca
            _entityManager.AddComponentData(prototypeEntity, new URPMaterialPropertyBaseColor { Value = color.white }); // clr
            // TODO add support for parenting
            _entityManager.AddComponentData(prototypeEntity, new Parent { Value = _parentEntity }); // parent
            _entityManager.AddComponentData(prototypeEntity, new HierarchyLevel { Level = 1 }); // parent hierarchy
            _entityManager.AddComponentData(prototypeEntity, new InstanceComponent()); // other
            
            // disable rendering, mesh is not visible
            _entityManager.SetComponentEnabled<MaterialMeshInfo>(prototypeEntity, false);
            
            return prototypeEntity;
        }
    }
}