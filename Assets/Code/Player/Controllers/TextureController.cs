using System;
using BH.Player.Components;
using BH.Player.Systems;
using BH.Shared;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.Rendering;

namespace BH.Player.Controllers
{
    public class TextureController : IDisposable
    {
        private readonly int _entityCount;
        private readonly World _world;
        private EntityManager _entityManager;
        private NativeArray<Entity> _entities;
        private Entity _rootEntity;

        private readonly Material[] _renderMaterials;
        private readonly Mesh[] _renderMeshes;
        private SystemHandle _systemHandle;

        public TextureController(LevelPlayerSettings settings)
        {
            _entityCount = settings.MaxFrameInstances;
            _world = World.DefaultGameObjectInjectionWorld;
            _entityManager = _world.EntityManager;
            
            _renderMaterials = new[] { settings.TextureMaterial };
            _renderMeshes = new[] { settings.TextureMesh };
            _systemHandle = _world.GetOrCreateSystem<RenderTextureSystem>();
            
            CreateEntities();
            
            ref var system = ref _world.Unmanaged.GetUnsafeSystemRef<RenderTextureSystem>(_systemHandle);
            system.Init(_rootEntity, _entities);
        }
        public void Dispose()
        {
            if (_world.IsCreated)
            {
                _world.DestroySystem(_systemHandle);
                _entityManager.DestroyEntity(_entities);
                _entityManager.DestroyEntity(_rootEntity);
            }
            _entities.Dispose();
        }

        public void Simulate(LevelPlayerInstanceData data)
        {
            ref var system = ref _world.Unmanaged.GetUnsafeSystemRef<RenderTextureSystem>(_systemHandle);
            
            system.UpdateData(data);
            _systemHandle.Update(_world.Unmanaged);
        }

        private void CreateEntities()
        {
            _rootEntity = CreateParentEntity();
            var prototypeEntity = CreatePrototypeEntity();
            _entities = _entityManager.Instantiate(prototypeEntity, _entityCount, Allocator.Persistent);
            _entityManager.DestroyEntity(prototypeEntity);
        }
        private Entity CreateParentEntity()
        {
            var parentEntity = _entityManager.CreateEntity();
            _entityManager.AddComponentData(parentEntity, InstanceTransform.Default);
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

            var prototype = _entityManager.CreateEntity();
            
            _entityManager.AddComponentData(prototype, InstanceTransform.Default);
            _entityManager.AddComponentData(prototype, new LocalToWorld { Value = float4x4.identity });
            _entityManager.AddComponentData(prototype, new URPMaterialPropertyBaseColor { Value = color.white });
            _entityManager.AddComponentData(prototype, new Parent { Value = _rootEntity });
            RenderMeshUtility.AddComponents(prototype, _entityManager, desc, renderMeshArray, materialMeshInfo);
            
            // disable rendering, mesh is not visible
            _entityManager.SetComponentEnabled<MaterialMeshInfo>(prototype, false);
            
            return prototype;
        }
    }
}