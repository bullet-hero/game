using System;
using BH.Core;
using BH.Core.Models.Components;
using BH.Core.Models.Primitives;
using BH.Core.Utils;
using BH.GamePlayer.Jobs;
using BH.GamePlayer.Models;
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

        public TexturesProvider(GameResources gameResources, ref LevelFrameState state)
        {
            _world = World.DefaultGameObjectInjectionWorld;
            _entityManager = _world.EntityManager;

            _renderMaterials = new[] { gameResources.TextureMaterial };
            _renderMeshes = new[] { gameResources.TextureMesh };

            _entities = CreateEntities(state.Capacities.Textures, 0);
            Rebind(ref state);
        }

        /// <summary>
        /// Matches the entity pool to the frame state's current texture capacity. Rebinding
        /// RenderInstancesSystem is unconditional whenever anything was reallocated: the system
        /// caches IdsFrameGroup/TextureInstancesFrameGroup <b>by value</b>, so after a realloc it
        /// would otherwise keep reading freed native memory.
        /// </summary>
        public void EnsureCapacity(ref LevelFrameState state, FrameCapacityChange change)
        {
            var maxCount = state.Capacities.Textures;
            if (maxCount > _entities.Length)
            {
                var added = CreateEntities(maxCount - _entities.Length, _entities.Length);
                var entities = new NativeArray<Entity>(maxCount, Allocator.Persistent);
                NativeArray<Entity>.Copy(_entities, entities, _entities.Length);
                NativeArray<Entity>.Copy(added, 0, entities, _entities.Length, added.Length);

                added.Dispose();
                _entities.Dispose();
                _entities = entities;
            }
            else if (maxCount < _entities.Length)
            {
                var removed = _entities.GetSubArray(maxCount, _entities.Length - maxCount);
                _entityManager.DestroyEntity(removed);

                var entities = new NativeArray<Entity>(maxCount, Allocator.Persistent);
                NativeArray<Entity>.Copy(_entities, entities, maxCount);

                _entities.Dispose();
                _entities = entities;
            }

            if (change.Any) Rebind(ref state);
        }

        private NativeArray<Entity> CreateEntities(int count, int indexOffset)
        {
            var prototypeEntity = CreatePrototypeEntity();
            var entities = _entityManager.Instantiate(prototypeEntity, count, Allocator.Persistent);

            for (var i = 0; i < count; i++)
            {
                var entity = entities[i];
                var textureIndex = indexOffset + i;
                _entityManager.SetComponentData(entity, ComponentUtils.CreateTextureIndex(textureIndex));
#if DEBUG
                _entityManager.SetName(entity, NameUtils.GetTextureName(textureIndex));
#endif
            }

            _entityManager.DestroyEntity(prototypeEntity);
            return entities;
        }
        private void Rebind(ref LevelFrameState state)
        {
            var handle = _world.GetOrCreateSystem<RenderInstancesSystem>();
            ref var system = ref _world.Unmanaged.GetUnsafeSystemRef<RenderInstancesSystem>(handle);
            system.Init(_entities, ref state);
        }
        public void Dispose()
        {
            if (_world.IsCreated)
            {
                _entityManager.DestroyEntity(_entities);
            }
            _entities.Dispose();
        }

        // Force zero textures to render immediately - see LevelPlayer.ClearFrame.
        // RenderInstancesSystem reads FrameIds.TextureInstanceCount fresh every
        // PresentationSystemGroup tick (no cached state of its own), so zeroing it here hides
        // whatever was on screen; the next LevelFrameStateBuilder.Build recomputes it from the
        // real simulated frame as usual.
        public void Clear(ref LevelFrameState state) => state.FrameIds.TextureInstanceCount = 0;

        private Entity CreatePrototypeEntity()
        {
            var desc = new RenderMeshDescription(ShadowCastingMode.Off);
            var renderMeshArray = new RenderMeshArray(_renderMaterials, _renderMeshes);

            // material change (material from registered batchMaterialId.value) (can't direct change texture)
            var materialMeshInfo = MaterialMeshInfo.FromRenderMeshArrayIndices(0, 0);

            var prototype = _entityManager.CreateEntity();
            
            _entityManager.AddComponentData(prototype, new LocalToWorld { Value = new float4x4() }); // float4x4.identity
            _entityManager.AddComponentData(prototype, ComponentUtils.CreateTextureIndex(FrameIndex.Invalid));
            _entityManager.AddComponentData(prototype, ComponentUtils.CreateBaseMapUV(defaults.uv));
            _entityManager.AddComponentData(prototype, ComponentUtils.CreateBaseColor(color.white));
            _entityManager.AddComponentData(prototype, ComponentUtils.CreateColorBL(color.white));
            _entityManager.AddComponentData(prototype, ComponentUtils.CreateColorBR(color.white));
            _entityManager.AddComponentData(prototype, ComponentUtils.CreateColorTL(color.white));
            _entityManager.AddComponentData(prototype, ComponentUtils.CreateColorTR(color.white));
            RenderMeshUtility.AddComponents(prototype, _entityManager, desc, renderMeshArray, materialMeshInfo);
            
            // disable rendering, mesh is not visible
            // _entityManager.SetComponentEnabled<MaterialMeshInfo>(prototype, false);
            
            return prototype;
        }
    }
}