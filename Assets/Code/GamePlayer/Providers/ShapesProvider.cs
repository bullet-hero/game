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
    // TWO prototypes, because the opaque/transparent split is an ARCHETYPE split, not a material one.
    // RenderMeshUtility.AddComponents attaches Entities Graphics' DepthSorted_Tag when the template
    // material's _Surface is 1, the tag is baked into the archetype at prototype creation, and adding
    // or removing a component at runtime is a structural change - an EntityCommandBuffer, a sync
    // point and a chunk move, per entity, per frame. So an object cannot switch pools; it can only be
    // ASSIGNED to one while the frame is built, by being given an index in that pool's range.
    //
    // That tag is also why the split is worth having at all: it sorts back to front, which is the
    // single worst order for early-Z. The opaque prototype exists to not have it.
    //
    // One entity array, partitioned rather than two arrays: opaque holds [0, ShapesOpaque) and
    // transparent the rest, so every per-shape frame buffer stays a single array indexed one way, and
    // BuildInstancesJob/BuildInstancesParentingJob did not have to learn about pools at all.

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

            // RenderMeshUtility.AddComponents writes RenderBounds ONCE, from the prototype's own mesh,
            // and nothing recomputes it when MaterialMeshInfo.Mesh changes per entity every frame. So
            // the prototype gets the union of every baked shape instead of the quad's own bounds -
            // too-small bounds make objects vanish near the frustum edge, which reads as a culling bug
            // and is miserable to trace back to here.
            _renderBounds = gameResources.ShapePresets != null
                ? gameResources.ShapePresets.UnionBounds
                : new Bounds(Vector3.zero, Vector3.one);

            Rebuild(ref state);
        }

        /// <summary>
        /// Matches the entity pool to the frame state's current shape capacities. Rebinding
        /// RenderInstancesSystem is unconditional whenever anything was reallocated: the system
        /// caches IdsFrameGroup/ShapeInstancesFrameGroup <b>by value</b>, so after a realloc it
        /// would otherwise keep reading freed native memory.
        /// </summary>
        public void EnsureCapacity(ref LevelFrameState state, FrameCapacityChange change)
        {
            var opaque = state.Capacities.ShapesOpaque;
            var total = state.Capacities.ShapesTotal;

            // Growing either half moves the boundary between them, so every transparent entity's
            // stamped index shifts. Rebuilding both pools wholesale is the honest way to handle that -
            // patching indexes in place would leave the two halves disagreeing about where they start
            // for exactly one frame, which is a class of bug not worth the allocation it saves.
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
        // THE SYSTEM IS TOLD FIRST, AND THAT ORDER IS THE WHOLE FIX. RenderInstancesSystem caches
        // IdsFrameGroup and ShapeInstancesFrameGroup BY VALUE - handles, not buffers - so once
        // LevelFrameState is disposed it schedules a job over freed native memory on every
        // PresentationSystemGroup tick. Nothing ever set its _initialized back to false, so it did
        // that for the rest of the session: Init had a caller and its counterpart did not exist.
        //
        // Unbinding before DestroyEntity means no tick between the two can find a live query and a
        // dead frame state; DestroyEntity is a structural change and therefore a sync point, so any
        // job already in flight is finished before the entities go.

        public void Dispose()
        {
            Unbind();

            if (!_entities.IsCreated) return;

            if (_world.IsCreated) _entityManager.DestroyEntity(_entities);
            _entities.Dispose();
        }

        // THE THIRD END OF THE BY-VALUE CACHE, and the one that was missing. Rebinding covers the
        // handles this provider hands the system; unbinding covers the system outliving the state.
        // Neither covers the job ALREADY IN FLIGHT: RenderShapeInstancesChunkJob is the only thing
        // in this assembly that is scheduled and not Complete()d - PresentationSystemGroup owns its
        // completion - and it holds ShapeMatrices/ShapeVisibles/MaterialIds/MeshIds by value. So a
        // reallocation frees exactly the buffers a running job is reading.
        //
        // The free happens in LevelFrameState.Resize/EnsureCapacity, BEFORE this provider is called
        // at all, so the sync cannot live in EnsureCapacity below - by then the memory is gone. It
        // is LevelPlayer that must call this first, and both of its capacity paths do.
        //
        // WHY IT NEVER SHOWED UP IN THE EDITOR: ENABLE_UNITY_COLLECTIONS_CHECKS is on there, so the
        // safety system either throws or forces the sync itself. A player has neither, and the first
        // build to ship with BH_USE_BURST actually defined is where it turned into a hard crash.
        // Dispose does not need this - it unbinds and then DestroyEntity, a structural change and
        // therefore a sync point, all before LevelFrameState is disposed.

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

        // Force zero shapes to render immediately - see LevelPlayer.ClearFrame.
        // RenderInstancesSystem holds the frame groups by value but reads the COUNTS out of them
        // fresh every PresentationSystemGroup tick, so zeroing them here hides whatever was on
        // screen; the next LevelFrameStateBuilder.Build recomputes them from the real simulated
        // frame as usual.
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

            // Both indices point at the single entry above. Nothing renders through the RenderMeshArray
            // any more - MaterialMeshInfo is overwritten per entity every frame with runtime
            // BatchMaterialID/BatchMeshID values - but AddComponents needs a valid pair to build the
            // archetype from, and it is the material here that decides whether DepthSorted_Tag lands.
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
