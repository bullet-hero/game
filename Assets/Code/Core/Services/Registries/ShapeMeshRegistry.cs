using System.Collections.Generic;
using BH.Core.Models.Scriptables;
using BH.SDK.Models.Primitives.Resources;
using Unity.Entities;
using Unity.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace BH.Core.Services.Registries
{
    // Mirrors TextureRegistry, for meshes: a texture resource id resolves to the BatchMeshID of the
    // baked geometry for that shape. The id is the same single integer the atlas cell, the collider
    // preset and the ColliderId already share, so nothing new has to be threaded through the model.
    //
    // Everything unresolvable falls back to the quad, and that is a feature rather than a guard: a
    // user-imported PNG has no baked shape and never will, so the quad path has to survive
    // permanently alongside the per-shape one.

    public class ShapeMeshRegistry
    {
        private readonly Dictionary<TextureResourceId, int> _meshIds;
        private readonly EntitiesGraphicsSystem _entitiesGraphicsSystem;

        private BatchMeshID _fallbackMeshId;
        private bool _hasFallback;

        /// <summary> BatchMeshID of the shared quad, used by anything without baked geometry. </summary>
        public int FallbackMeshId => _hasFallback ? (int)_fallbackMeshId.value : 0;

        public ShapeMeshRegistry(int initialCapacity = 128)
        {
            _meshIds = new Dictionary<TextureResourceId, int>(initialCapacity);

            var world = World.DefaultGameObjectInjectionWorld;
            _entitiesGraphicsSystem = world.GetOrCreateSystemManaged<EntitiesGraphicsSystem>();
        }

        public int GetMeshId(TextureResourceId textureResourceId) =>
            _meshIds.TryGetValue(textureResourceId, out var meshId) ? meshId : FallbackMeshId;

        public void RegisterFallback(Mesh quad)
        {
            if (_hasFallback || quad == null) return;
            _fallbackMeshId = _entitiesGraphicsSystem.RegisterMesh(quad);
            _hasFallback = true;
        }

        /// <summary> Registers every baked shape mesh, index-aligned with the atlas cells. </summary>
        public void RegisterGameDefined(ShapeMeshLibraryScriptable library, int presetsCount)
        {
            if (library == null) return;

            for (var index = 0; index < presetsCount; index++)
            {
                var mesh = library.GetMesh(index);
                if (mesh == null) continue;

                var textureResourceId = GameResources.GetTextureResourceId(index);
                if (_meshIds.ContainsKey(textureResourceId)) continue;

                _meshIds[textureResourceId] = (int)_entitiesGraphicsSystem.RegisterMesh(mesh).value;
            }
        }

        public void Clear()
        {
            if (_entitiesGraphicsSystem.World != null)
            {
                foreach (var meshId in _meshIds.Values)
                    _entitiesGraphicsSystem.UnregisterMesh(new BatchMeshID { value = (uint)meshId });

                if (_hasFallback) _entitiesGraphicsSystem.UnregisterMesh(_fallbackMeshId);
            }

            _meshIds.Clear();
            _hasFallback = false;
        }
    }
}
