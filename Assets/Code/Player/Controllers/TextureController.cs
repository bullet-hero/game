using System;
using BH.Player.Models;
using BH.Player.Systems;
using BH.Player.Utils;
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
            system.Init(_entities);
        }
        public void Dispose()
        {
            if (_world.IsCreated)
            {
                _world.DestroySystem(_systemHandle);
                _entityManager.DestroyEntity(_entities);
            }
            _entities.Dispose();
        }

        public void Simulate(LevelFrameData data)
        {
            ref var system = ref _world.Unmanaged.GetUnsafeSystemRef<RenderTextureSystem>(_systemHandle);
            
            system.UpdateData(data);
            _systemHandle.Update(_world.Unmanaged);
        }

        private void CreateEntities()
        {
            // _cameraEntity = CreateCameraEntity();
            var prototypeEntity = CreatePrototypeEntity();
            
            _entities = _entityManager.Instantiate(prototypeEntity, _entityCount, Allocator.Persistent);
            
            #if DEBUG
            for (var i = 0; i < _entityCount; i++)
                _entityManager.SetName(_entities[i], NameUtils.GetTextureName(i));
            #endif
            
            _entityManager.DestroyEntity(prototypeEntity);
        }
        private Entity CreateCameraEntity()
        {
            var rootEntity = _entityManager.CreateEntity();
            _entityManager.AddComponentData(rootEntity, InstanceTransform.Default);
            _entityManager.AddComponentData(rootEntity, new LocalToWorld { Value = float4x4.identity });
            _entityManager.AddComponentData(rootEntity, new InstanceParent { Value = Entity.Null });
            
            #if DEBUG
            _entityManager.SetName(rootEntity, NameUtils.CameraName);
            #endif
            
            return rootEntity;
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
            _entityManager.AddComponentData(prototype, new InstanceParent { Value = Entity.Null });
            RenderMeshUtility.AddComponents(prototype, _entityManager, desc, renderMeshArray, materialMeshInfo);
            
            // disable rendering, mesh is not visible
            _entityManager.SetComponentEnabled<MaterialMeshInfo>(prototype, false);
            
            return prototype;
        }
    }
}