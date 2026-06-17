using System;
using BH.Core;
using BH.GamePlayer.Jobs;
using BH.GamePlayer.Utils;
using BH.SDK.Rules;
using BH.Shared;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.Rendering;

namespace BH.GamePlayer.Providers
{
    public class TexturesProvider : IDisposable
    {
        private readonly World _world;
        private EntityManager _entityManager;
        private NativeArray<Entity> _entities;

        private readonly Material[] _renderMaterials;
        private readonly Mesh[] _renderMeshes;
        private SystemHandle _systemHandle;

        public TexturesProvider(GameResources gameResources, LevelFrameStateSettings stateSettings)
        {
            var maxCount = stateSettings.MaxFrameInstances;
            _world = World.DefaultGameObjectInjectionWorld;
            _entityManager = _world.EntityManager;
            
            _renderMaterials = new[] { gameResources.TextureMaterial };
            _renderMeshes = new[] { gameResources.TextureMesh };
            _systemHandle = _world.GetOrCreateSystem<RenderInstancesSystem>();
            
            var prototypeEntity = CreatePrototypeEntity();
            
            _entities = _entityManager.Instantiate(prototypeEntity, maxCount, Allocator.Persistent);
            
            for (var i = 0; i < maxCount; i++)
            {
                var entity = _entities[i];
                _entityManager.SetComponentData(entity, new TextureInstanceIndexComponent { Value = i });
#if DEBUG
                _entityManager.SetName(entity, NameUtils.GetTextureName(i));
#endif
            }
            
            _entityManager.DestroyEntity(prototypeEntity);
            
            ref var system = ref _world.Unmanaged.GetUnsafeSystemRef<RenderInstancesSystem>(_systemHandle);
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

        public void Apply(ref LevelFrameState state)
        {
            ref var system = ref _world.Unmanaged.GetUnsafeSystemRef<RenderInstancesSystem>(_systemHandle);
            
            system.UpdateData(ref state);
            _systemHandle.Update(_world.Unmanaged);
        }

        private Entity CreateCameraEntity()
        {
            var rootEntity = _entityManager.CreateEntity();
            _entityManager.AddComponentData(rootEntity, new LocalToWorld { Value = float4x4.identity });
            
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
            
            _entityManager.AddComponentData(prototype, new TextureInstanceIndexComponent { Value = IdRules.InvalidInstanceIndex });
            _entityManager.AddComponentData(prototype, new LocalToWorld { Value = float4x4.identity });
            _entityManager.AddComponentData(prototype, new URPMaterialPropertyBaseColor { Value = color.white });
            RenderMeshUtility.AddComponents(prototype, _entityManager, desc, renderMeshArray, materialMeshInfo);
            
            // disable rendering, mesh is not visible
            _entityManager.SetComponentEnabled<MaterialMeshInfo>(prototype, false);
            
            return prototype;
        }
    }
}