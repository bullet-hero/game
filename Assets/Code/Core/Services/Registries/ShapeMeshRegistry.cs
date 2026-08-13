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
    // Mirrors TextureRegistry, for meshes: a SHAPE id resolves to the BatchMeshID of that shape's
    // geometry. It used to be keyed by texture, which is what made a level unable to draw a triangle
    // painted with its own image - the mesh was implied by the atlas cell, so the two could never
    // disagree. Keying by shape is what separates them.
    //
    // Two tiers, one map. A built-in shape resolves to a mesh baked at edit time
    // (ShapeMeshLibraryScriptable); a level's own CompositeShape gets one built here at load and
    // destroyed at unload. Nothing downstream can tell them apart, which is the point - the same
    // ShapeId field accepts either.
    //
    // An unresolvable id is NOT substituted with a quad. Under the old texture keying a fallback was
    // required, because a user-imported PNG genuinely had no geometry of its own; now every shape
    // either has a mesh or is deliberately Null, and quietly drawing a square in place of a missing
    // one would hide the bug behind plausible-looking output.

    public class ShapeMeshRegistry
    {
        private readonly Dictionary<ShapeId, int> _meshIds;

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
            _meshIds = new Dictionary<ShapeId, int>(initialCapacity);
            _meshes = new Dictionary<ShapeId, Mesh>(initialCapacity);
            _ownedMeshes = new Dictionary<ShapeId, Mesh>(initialCapacity);

            var world = World.DefaultGameObjectInjectionWorld;
            _entitiesGraphicsSystem = world.GetOrCreateSystemManaged<EntitiesGraphicsSystem>();
        }

        /// <summary> Mesh registered for this shape, if any. False means "draw nothing", which is
        /// also what ShapeId.Null means - the caller does not distinguish. </summary>
        public bool TryGetMeshId(ShapeId shapeId, out int meshId) => _meshIds.TryGetValue(shapeId, out meshId);

        /// <summary> The mesh object itself, for consumers outside ECS (a VFX graph's particle
        /// geometry). Same answer as TryGetMeshId, in the other currency. </summary>
        public bool TryGetMesh(ShapeId shapeId, out Mesh mesh) => _meshes.TryGetValue(shapeId, out mesh);

        // ECS says "draw nothing" by absence - MeshIds[i] == 0 and the slot is skipped. A VFX graph
        // has no such option: VisualEffect.SetMesh THROWS ArgumentNullException on null, and leaving
        // the property unpushed hands the slot back to the graph's own authored mesh, which is the
        // quad. So the absence needs an object, and one degenerate triangle is the smallest thing
        // that is unambiguously valid - three coincident vertices give the rasterizer zero area, so
        // not one fragment is ever shaded, while every buffer a mesh output binds is real. A mesh
        // with no vertices at all is the tempting version and is not worth it: a zero-length vertex
        // or index buffer is not guaranteed to survive being bound.
        //
        // It outlives Clear deliberately. Clear drops the id registrations for a level, but a pool
        // slot can still be holding this mesh when it runs, and handing a VisualEffect a destroyed
        // Mesh is the failure this whole member exists to avoid. One mesh per session, no id.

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

        /// <summary> Registers every baked shape mesh. The library is indexed the way the bake
        /// produced it - aligned with the atlas cell index - while the map is keyed by the preset's
        /// own ShapeId, which is the identity a level file actually stores. </summary>
        public void RegisterGameDefined(ShapeMeshLibraryScriptable library,
            IReadOnlyList<CompositeShapeScriptable> shapes)
        {
            if (library == null || shapes == null) return;

            for (var index = 0; index < shapes.Count; index++)
            {
                var shape = shapes[index];
                if (shape == null) continue;

                var mesh = library.GetMesh(index);
                if (mesh == null) continue;

                var shapeId = shape.ShapeId;
                if (_meshIds.ContainsKey(shapeId)) continue;

                _meshIds[shapeId] = (int)_entitiesGraphicsSystem.RegisterMesh(mesh).value;
                _meshes[shapeId] = mesh;
            }
        }

        /// <summary> Builds and registers a mesh for a level-defined shape, from the authored
        /// coordinates - same rule the built-in presets follow. </summary>
        public void RegisterUserDefined(CompositeShape shape)
        {
            if (shape == null || !shape.ShapeId.IsEnabled()) return;
            if (_meshIds.ContainsKey(shape.ShapeId)) return;
            if (shape.Indices.Count < 3) return;

            var mesh = ShapeMeshUtils.CreateMesh(shape.Vertices, shape.Indices,
                $"Shape_{shape.ShapeId.value}");

            _ownedMeshes[shape.ShapeId] = mesh;
            _meshes[shape.ShapeId] = mesh;
            _meshIds[shape.ShapeId] = (int)_entitiesGraphicsSystem.RegisterMesh(mesh).value;
        }

        /// <summary> Drops a level-defined shape's mesh. Leaves a game-defined id alone - those live
        /// for the whole app session. </summary>
        public void UnregisterUserDefined(ShapeId shapeId)
        {
            if (!_ownedMeshes.TryGetValue(shapeId, out var mesh)) return;

            if (_meshIds.TryGetValue(shapeId, out var meshId) && _entitiesGraphicsSystem.World != null)
                _entitiesGraphicsSystem.UnregisterMesh(new BatchMeshID { value = (uint)meshId });

            _meshIds.Remove(shapeId);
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
                foreach (var meshId in _meshIds.Values)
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
            if (!shapeId.IsEnabled() || _meshIds.ContainsKey(shapeId)) return;
            BHLogger.LogWarning($"No mesh registered for {shapeId} - objects using it draw nothing.",
                null, nameof(ShapeMeshRegistry));
        }
    }
}
