using System.Collections.Generic;
using BH.Core.Models.Scriptables;
using BH.Core.Utils;
using BH.SDK.Models.Data;
using BH.SDK.Models.Primitives;
using BH.Shared.Logging;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace BH.Core.Services.Registries
{
    // Resolves a SHAPE id to the BatchMeshID of its geometry: baked built-ins and a level's own
    // CompositeShape share one map. An unresolvable id draws nothing, never a quad.
    // Why: Docs/Architecture/RESOURCES.md

    public class ShapeMeshRegistry
    {
        private readonly MeshIdMap _meshIds;

        // The managed Mesh behind every registered id, baked and built alike. ECS draws off the
        // BatchMeshID above and needs none of these, but a VFX graph is handed the object itself
        // (VisualEffect.SetMesh), and there is no way back from a batch id to it.
        private readonly Dictionary<ShapeId, Mesh> _meshes;

        // Only the meshes this registry BUILT, so unregistering destroys exactly those and never a
        // baked sub-asset of the shape library - destroying one of those would empty the asset on
        // disk for every level afterwards.
        private readonly Dictionary<ShapeId, Mesh> _ownedMeshes;

        private readonly EntitiesGraphicsSystem _entitiesGraphicsSystem;

        private Mesh _emptyMesh;

        public ShapeMeshRegistry(int initialCapacity = 128)
        {
            _meshIds = new MeshIdMap(initialCapacity);
            _meshes = new Dictionary<ShapeId, Mesh>(initialCapacity);
            _ownedMeshes = new Dictionary<ShapeId, Mesh>(initialCapacity);

            var world = World.DefaultGameObjectInjectionWorld;
            _entitiesGraphicsSystem = world.GetOrCreateSystemManaged<EntitiesGraphicsSystem>();
        }

        /// <summary> Mesh registered for this shape, if any. False means "draw nothing", which is
        /// also what ShapeId.Null means - the caller does not distinguish. </summary>
        public bool TryGetMeshId(ShapeId shapeId, out int meshId) => _meshIds.TryGetMeshId(shapeId, out meshId);

        /// <summary> The shape a drawn mesh id belongs to - the way back from a frame's MeshIds to
        /// the geometry. False for an id this registry never handed out. </summary>
        public bool TryGetShapeId(int meshId, out ShapeId shapeId) => _meshIds.TryGetShapeId(meshId, out shapeId);

        /// <summary> The mesh object itself, for consumers outside ECS (a VFX graph's particle
        /// geometry). Same answer as TryGetMeshId, in the other currency. </summary>
        public bool TryGetMesh(ShapeId shapeId, out Mesh mesh) => _meshes.TryGetValue(shapeId, out mesh);

        // VFX Graph cannot take null (SetMesh throws; unset falls back to the graph's quad): one
        // degenerate triangle that shades nothing. Outlives Clear, a pool slot may still hold it.

        /// <summary> A mesh that draws nothing, for a consumer that cannot express the absence of
        /// one. Never registered under any ShapeId - ask for it explicitly. </summary>
        public Mesh EmptyMesh => _emptyMesh != null ? _emptyMesh : _emptyMesh = CreateEmptyMesh();

        private static Mesh CreateEmptyMesh()
        {
            var vertices = new[] { float2.zero, float2.zero, float2.zero };
            var mesh = ShapeMeshUtils.CreateMesh(vertices, new[] { 0, 1, 2 }, "Shape_Empty");
            mesh.hideFlags = HideFlags.HideAndDontSave;
            return mesh;
        }

        // No index arithmetic left. The mesh used to live in a second asset that had to stay
        // aligned with the preset array, so this walked positions and trusted the two to agree;
        // an entry owns its own mesh now, so there is nothing to line up and nothing to get wrong.

        /// <summary> Registers every generated shape mesh, keyed by the id a level file stores. </summary>
        public void RegisterGameDefined(ShapePresetLibraryScriptable library)
        {
            if (library == null) return;

            foreach (var entry in library.Entries)
            {
                if (entry?.Mesh == null) continue;

                var shapeId = entry.ShapeId;
                if (_meshIds.Contains(shapeId)) continue;

                _meshIds.Set(shapeId, (int)_entitiesGraphicsSystem.RegisterMesh(entry.Mesh).value);
                _meshes[shapeId] = entry.Mesh;
            }
        }

        /// <summary> Builds and registers a mesh for a level-defined shape, from the authored
        /// coordinates - same rule the built-in presets follow. </summary>
        public void RegisterUserDefined(CompositeShape shape)
        {
            if (shape == null || !shape.ShapeId.IsEnabled()) return;
            if (_meshIds.Contains(shape.ShapeId)) return;
            if (shape.Indices.Count < 3) return;

            var mesh = ShapeMeshUtils.CreateMesh(shape.Vertices, shape.Indices,
                $"Shape_{shape.ShapeId.value}");

            _ownedMeshes[shape.ShapeId] = mesh;
            _meshes[shape.ShapeId] = mesh;
            _meshIds.Set(shape.ShapeId, (int)_entitiesGraphicsSystem.RegisterMesh(mesh).value);
        }

        /// <summary> Drops a level-defined shape's mesh. Leaves a game-defined id alone - those live
        /// for the whole app session. </summary>
        public void UnregisterUserDefined(ShapeId shapeId)
        {
            if (!_ownedMeshes.TryGetValue(shapeId, out var mesh)) return;

            if (_meshIds.Remove(shapeId, out var meshId) && _entitiesGraphicsSystem.World != null)
                _entitiesGraphicsSystem.UnregisterMesh(new BatchMeshID { value = (uint)meshId });

            _meshes.Remove(shapeId);
            _ownedMeshes.Remove(shapeId);
            if (mesh != null) Object.Destroy(mesh);
        }

        /// <summary> Rebuilds one level-defined shape's mesh after an edit. </summary>
        public void UpdateUserDefined(CompositeShape shape)
        {
            if (shape == null) return;
            UnregisterUserDefined(shape.ShapeId);
            RegisterUserDefined(shape);
        }

        public void Clear()
        {
            if (_entitiesGraphicsSystem.World != null)
            {
                foreach (var meshId in _meshIds.MeshIds)
                    _entitiesGraphicsSystem.UnregisterMesh(new BatchMeshID { value = (uint)meshId });
            }

            foreach (var mesh in _ownedMeshes.Values)
            {
                if (mesh != null) Object.Destroy(mesh);
            }

            _meshIds.Clear();
            _meshes.Clear();
            _ownedMeshes.Clear();
        }

        /// <summary> Reports a shape referenced by an object that resolves to no mesh. Called on
        /// level load rather than per frame - a job cannot log. </summary>
        public void WarnUnresolved(ShapeId shapeId)
        {
            if (!shapeId.IsEnabled() || _meshIds.Contains(shapeId)) return;
            BHLogger.LogWarning($"No mesh registered for {shapeId} - objects using it draw nothing.",
                null, nameof(ShapeMeshRegistry));
        }

        // Both directions kept in step. RegisterMesh hands one Mesh the same id every time, so two
        // shapes can share a mesh id: the reverse side names one owner and passes it on when it leaves.

        /// <summary> ShapeId to mesh id and back, the reverse side in step with the forward. </summary>
        internal sealed class MeshIdMap
        {
            private readonly Dictionary<ShapeId, int> _meshIds;
            private readonly Dictionary<int, ShapeId> _shapeIds;

            public MeshIdMap(int initialCapacity)
            {
                _meshIds = new Dictionary<ShapeId, int>(initialCapacity);
                _shapeIds = new Dictionary<int, ShapeId>(initialCapacity);
            }

            /// <summary> Every registered mesh id, once per shape: a shared id once per sharer. </summary>
            public Dictionary<ShapeId, int>.ValueCollection MeshIds => _meshIds.Values;

            public bool Contains(ShapeId shapeId) => _meshIds.ContainsKey(shapeId);

            public bool TryGetMeshId(ShapeId shapeId, out int meshId) => _meshIds.TryGetValue(shapeId, out meshId);

            public bool TryGetShapeId(int meshId, out ShapeId shapeId) => _shapeIds.TryGetValue(meshId, out shapeId);

            /// <summary> Maps the shape to the mesh id, replacing whatever it mapped to before. </summary>
            public void Set(ShapeId shapeId, int meshId)
            {
                Remove(shapeId, out _);
                _meshIds[shapeId] = meshId;
                _shapeIds.TryAdd(meshId, shapeId);
            }

            /// <summary> Unmaps the shape; false when it was not mapped. </summary>
            public bool Remove(ShapeId shapeId, out int meshId)
            {
                if (!_meshIds.Remove(shapeId, out meshId)) return false;
                if (!_shapeIds.TryGetValue(meshId, out var owner) || owner != shapeId) return true;

                _shapeIds.Remove(meshId);
                foreach (var pair in _meshIds)
                {
                    if (pair.Value != meshId) continue;
                    _shapeIds[meshId] = pair.Key;
                    break;
                }
                return true;
            }

            public void Clear()
            {
                _meshIds.Clear();
                _shapeIds.Clear();
            }
        }
    }
}
