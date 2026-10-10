using System;
using BH.Core;
using BH.Core.Models.Components;
using BH.Core.Models.Primitives;
using BH.Core.Utils;
using BH.GamePlayer.Jobs;
using BH.GamePlayer.Models;
using BH.GamePlayer.Utils;
using BH.SDK;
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
    // TWO prototypes: the opaque/transparent split is an ARCHETYPE split. DepthSorted_Tag is baked in at
    // prototype creation (material _Surface is 1) and cannot change per entity, so an object is ASSIGNED a
    // pool by its index range. One partitioned entity array: the jobs need not know pools.

#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
#endif
    public class ShapesProvider : IDisposable
    {
        private readonly World _world;
        private EntityManager _entityManager;
        private NativeArray<Entity> _entities;

        private readonly Material _materialOpaque;
        private readonly Material _materialTransparent;
        private readonly Mesh _fallbackMesh;
        private readonly Bounds _renderBounds;

        private int _opaqueCapacity;

        public ShapesProvider(GameResources gameResources, ref LevelFrameState state)
        {
            _world = World.DefaultGameObjectInjectionWorld;
            _entityManager = _world.EntityManager;

            _materialTransparent = gameResources.ShapeMaterialTransparent;
            _materialOpaque = gameResources.ShapeMaterialOpaque != null
                ? gameResources.ShapeMaterialOpaque
                : gameResources.ShapeMaterialTransparent;
            _fallbackMesh = gameResources.ShapeMesh;

            // RenderMeshUtility.AddComponents writes RenderBounds ONCE, from the prototype's own mesh, and
            // nothing recomputes it as the mesh varies per entity: the prototype gets the union of every
            // baked shape, or objects vanish near the frustum edge.
            _renderBounds = gameResources.ShapePresets != null
                ? gameResources.ShapePresets.UnionBounds
                : new Bounds(Vector3.zero, Vector3.one);

            Rebuild(ref state);
        }

        /// <summary>
        /// Matches the entity pool to the frame state's shape capacities. Rebinding RenderInstancesSystem is
        /// unconditional after any reallocation: it caches the groups <b>by value</b>.
        /// </summary>
        public void EnsureCapacity(ref LevelFrameState state, FrameCapacityChange change)
        {
            var opaque = state.Capacities.ShapesOpaque;
            var total = state.Capacities.ShapesTotal;

            // Growing either half moves the boundary and shifts every transparent entity's stamped index, so
            // both pools are rebuilt wholesale: patching would leave the halves disagreeing for one frame.
            if (opaque != _opaqueCapacity || total != _entities.Length)
            {
                Rebuild(ref state);
                return;
            }

            if (change.Any) Rebind(ref state);
        }

        private void Rebuild(ref LevelFrameState state)
        {
            if (_entities.IsCreated)
            {
                if (_world.IsCreated) _entityManager.DestroyEntity(_entities);
                _entities.Dispose();
            }

            _opaqueCapacity = state.Capacities.ShapesOpaque;
            var total = state.Capacities.ShapesTotal;

            _entities = new NativeArray<Entity>(total, Allocator.Persistent);
            CreateInto(_entities, 0, _opaqueCapacity, true);
            CreateInto(_entities, _opaqueCapacity, total - _opaqueCapacity, false);

            Rebind(ref state);
        }

        private void CreateInto(NativeArray<Entity> target, int start, int count, bool opaque)
        {
            if (count <= 0) return;

            var prototype = CreatePrototypeEntity(opaque);
            var created = _entityManager.Instantiate(prototype, count, Allocator.Temp);

            for (var i = 0; i < count; i++)
            {
                var entity = created[i];
                var shapeIndex = start + i;
                target[shapeIndex] = entity;
                _entityManager.SetComponentData(entity, ComponentUtils.CreateShapeIndex(shapeIndex));
#if DEBUG
                _entityManager.SetName(entity, NameUtils.GetShapeName(shapeIndex));
#endif
            }

            created.Dispose();
            _entityManager.DestroyEntity(prototype);
        }

        private void Rebind(ref LevelFrameState state)
        {
            var handle = _world.GetOrCreateSystem<RenderInstancesSystem>();
            ref var system = ref _world.Unmanaged.GetUnsafeSystemRef<RenderInstancesSystem>(handle);
            system.Init(_entities, ref state);
        }
        // THE SYSTEM IS TOLD FIRST: it caches the frame groups BY VALUE, so after LevelFrameState is disposed
        // it would schedule over freed memory every tick. Unbinding before DestroyEntity (a sync point)
        // leaves no tick a live query with a dead frame state.

        public void Dispose()
        {
            Unbind();

            if (!_entities.IsCreated) return;

            if (_world.IsCreated) _entityManager.DestroyEntity(_entities);
            _entities.Dispose();
        }

        // THE THIRD END OF THE BY-VALUE CACHE: RenderShapeInstancesChunkJob is scheduled and not Completed
        // here (PresentationSystemGroup owns it), so a reallocation frees what it reads. LevelFrameState
        // frees BEFORE this runs: LevelPlayer calls it first on both capacity paths (GamePlayer/CLAUDE.md).

        /// <summary> Finishes the presentation job before the buffers it reads are freed. Narrow on
        /// purpose - only this system's dependency, not every tracked job in the world. </summary>
        public void CompleteRenderJobs()
        {
            if (!_world.IsCreated) return;

            var handle = _world.GetExistingSystem<RenderInstancesSystem>();
            if (handle == SystemHandle.Null) return;

            _world.Unmanaged.ResolveSystemStateRef(handle).Dependency.Complete();
        }

        /// <summary> Closes the Init this provider opened. GetExisting rather than GetOrCreate: a
        /// world being torn down must not have a system created into it on the way out. </summary>
        private void Unbind()
        {
            if (!_world.IsCreated) return;

            var handle = _world.GetExistingSystem<RenderInstancesSystem>();
            if (handle == SystemHandle.Null) return;

            ref var system = ref _world.Unmanaged.GetUnsafeSystemRef<RenderInstancesSystem>(handle);
            system.Shutdown();
        }

        // Force zero shapes to render immediately (LevelPlayer.ClearFrame): the system reads the COUNTS fresh
        // every tick, so zeroing them hides what was on screen; the next Build recomputes them.
        public void Clear(ref LevelFrameState state)
        {
            state.FrameIds.ShapeOpaqueCount = 0;
            state.FrameIds.ShapeTransparentCount = 0;
        }

        private Entity CreatePrototypeEntity(bool opaque)
        {
            var material = opaque ? _materialOpaque : _materialTransparent;
            var desc = new RenderMeshDescription(ShadowCastingMode.Off);
            var renderMeshArray = new RenderMeshArray(new[] { material }, new[] { _fallbackMesh });

            // Both indices point at the single entry above: MaterialMeshInfo is overwritten per entity every
            // frame, but AddComponents needs a valid pair, and the material here decides whether
            // DepthSorted_Tag lands.
            var materialMeshInfo = MaterialMeshInfo.FromRenderMeshArrayIndices(0, 0);

            var prototype = _entityManager.CreateEntity();

            _entityManager.AddComponentData(prototype, new LocalToWorld { Value = new float4x4() });
            _entityManager.AddComponentData(prototype, ComponentUtils.CreateShapeIndex(FrameIndex.Invalid));
            _entityManager.AddComponentData(prototype, ComponentUtils.CreateBaseMapUV(defaults.uv));
            _entityManager.AddComponentData(prototype, ComponentUtils.CreateColorBL(color.white));
            _entityManager.AddComponentData(prototype, ComponentUtils.CreateColorBR(color.white));
            _entityManager.AddComponentData(prototype, ComponentUtils.CreateColorTL(color.white));
            _entityManager.AddComponentData(prototype, ComponentUtils.CreateColorTR(color.white));
            RenderMeshUtility.AddComponents(prototype, _entityManager, desc, renderMeshArray, materialMeshInfo);

            _entityManager.SetComponentData(prototype, new RenderBounds
            {
                Value = new AABB
                {
                    Center = _renderBounds.center,
                    Extents = _renderBounds.extents,
                },
            });

            return prototype;
        }
    }
}
