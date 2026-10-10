using System.Collections.Generic;
using BH.SDK.Models.Primitives.Resources;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace BH.Core.Services.Registries
{
    // Materials are keyed by TEXTURE: an opaque and a transparent variant per texture, refcounted
    // against it. Why: Docs/Architecture/RESOURCES.md

    public class TextureRegistry
    {
        private readonly Dictionary<TextureResourceId, (BatchMaterialID Opaque, BatchMaterialID Transparent, Texture
            Texture, float4 UV)> _indexes;

        private readonly Dictionary<BatchMaterialID, TextureResourceId> _batchId2Id;

        private readonly Dictionary<Texture, (BatchMaterialID Opaque, BatchMaterialID Transparent, int RefCount)>
            _materialsByTexture;

        // Unregistering a material id does not destroy the Material, hence this map keyed by id (not
        // by texture: a null-texture pair never enters _materialsByTexture) and walked by Clear.
        private readonly Dictionary<BatchMaterialID, Material> _materials = new();

        private readonly Material _templateOpaque;
        private readonly Material _templateTransparent;
        private readonly EntitiesGraphicsSystem _entitiesGraphicsSystem;

        public TextureResourceId GetTextureResourceId(BatchMaterialID batchMaterialId) => _batchId2Id[batchMaterialId];

        /// <summary> Transparent material for this texture - the default path, and what every
        /// existing caller means when it asks for "the" material. </summary>
        public BatchMaterialID GetBatchMaterialID(TextureResourceId textureResourceId) =>
            _indexes[textureResourceId].Transparent;

        public BatchMaterialID GetBatchMaterialID(TextureResourceId textureResourceId, bool opaque)
        {
            var content = _indexes[textureResourceId];
            return opaque ? content.Opaque : content.Transparent;
        }

        public Texture GetTexture(TextureResourceId textureResourceId) => _indexes[textureResourceId].Texture;
        public float4 GetTextureUV(TextureResourceId textureResourceId) => _indexes[textureResourceId].UV;

        // A texture that failed to load is never registered: a miss for an id taken from a LEVEL is
        // ordinary content, so such callers use the Try variant.

        public bool TryGetTexture(TextureResourceId textureResourceId, out Texture texture)
        {
            if (!_indexes.TryGetValue(textureResourceId, out var content))
            {
                texture = null;
                return false;
            }

            texture = content.Texture;
            return true;
        }

        public bool TryGetTextureUV(TextureResourceId textureResourceId, out float4 uv)
        {
            if (!_indexes.TryGetValue(textureResourceId, out var content))
            {
                uv = new float4(1f, 1f, 0f, 0f);
                return false;
            }

            uv = content.UV;
            return true;
        }

        public IReadOnlyDictionary<TextureResourceId, (BatchMaterialID Opaque, BatchMaterialID Transparent, Texture
            Texture, float4 UV)> Indexes => _indexes;

        public IReadOnlyDictionary<BatchMaterialID, TextureResourceId> BatchId2Indexes => _batchId2Id;

        public TextureRegistry(Material templateOpaque, Material templateTransparent, int initialCapacity = 16)
        {
            _indexes =
                new Dictionary<TextureResourceId, (BatchMaterialID, BatchMaterialID, Texture, float4)>(initialCapacity);
            _batchId2Id = new Dictionary<BatchMaterialID, TextureResourceId>(initialCapacity * 2);
            _materialsByTexture = new Dictionary<Texture, (BatchMaterialID, BatchMaterialID, int)>(initialCapacity);

            _templateOpaque = templateOpaque;
            _templateTransparent = templateTransparent;

            var world = World.DefaultGameObjectInjectionWorld;
            _entitiesGraphicsSystem = world.GetOrCreateSystemManaged<EntitiesGraphicsSystem>();
        }

        // "No texture" is a real registrable resource: bare tinted shapes resolve a material the same way.

        /// <summary> Registers the pair used by objects that draw a shape with no image on it. </summary>
        public BatchMaterialID RegisterNull()
            => Register(TextureResourceId.Null, null, new float4(1f, 1f, 0f, 0f));

        public BatchMaterialID Register(TextureResourceId textureResourceId, Texture texture, float4 uv)
        {
            if (_indexes.TryGetValue(textureResourceId, out var existing))
                return existing.Transparent;

            var pair = Acquire(texture);

            _indexes[textureResourceId] = (pair.Opaque, pair.Transparent, texture, uv);
            _batchId2Id[pair.Opaque] = textureResourceId;
            _batchId2Id[pair.Transparent] = textureResourceId;

            return pair.Transparent;
        }

        // The UV rect is the one non-load-input field, so this class is its single writer and no
        // reimport happens; an unregistered resource is ignored. Why: Docs/Architecture/RESOURCES.md

        /// <summary> Replaces a registered texture's default UV rect in place. </summary>
        public void SetTextureUV(TextureResourceId textureResourceId, float4 uv)
        {
            if (!_indexes.TryGetValue(textureResourceId, out var entry)) return;
            _indexes[textureResourceId] = (entry.Opaque, entry.Transparent, entry.Texture, uv);
        }

        // Keeps only the LAST resource id registered on a shared pair; editor lookups only.
        private (BatchMaterialID Opaque, BatchMaterialID Transparent) Acquire(Texture texture)
        {
            if (texture != null && _materialsByTexture.TryGetValue(texture, out var cached))
            {
                _materialsByTexture[texture] = (cached.Opaque, cached.Transparent, cached.RefCount + 1);
                return (cached.Opaque, cached.Transparent);
            }

            var opaqueMaterial = new Material(_templateOpaque) { mainTexture = texture };
            var transparentMaterial = new Material(_templateTransparent) { mainTexture = texture };

            var opaque = _entitiesGraphicsSystem.RegisterMaterial(opaqueMaterial);
            var transparent = _entitiesGraphicsSystem.RegisterMaterial(transparentMaterial);

            _materials[opaque] = opaqueMaterial;
            _materials[transparent] = transparentMaterial;

            if (texture != null) _materialsByTexture[texture] = (opaque, transparent, 1);
            return (opaque, transparent);
        }

        private void Release(Texture texture, BatchMaterialID opaque, BatchMaterialID transparent)
        {
            if (texture != null && _materialsByTexture.TryGetValue(texture, out var cached))
            {
                if (cached.RefCount > 1)
                {
                    _materialsByTexture[texture] = (cached.Opaque, cached.Transparent, cached.RefCount - 1);
                    return;
                }

                _materialsByTexture.Remove(texture);
            }

            // Destroyed even when the world is already gone, and that is the whole reason this is not
            // folded into the early return below: a material outlives the system that was handed its
            // id, so a torn-down world is exactly the case where nothing else would ever free it.
            DestroyMaterial(opaque);
            DestroyMaterial(transparent);

            if (_entitiesGraphicsSystem.World == null) return;
            _entitiesGraphicsSystem.UnregisterMaterial(opaque);
            _entitiesGraphicsSystem.UnregisterMaterial(transparent);
        }

        private void DestroyMaterial(BatchMaterialID batchMaterialId)
        {
            if (!_materials.Remove(batchMaterialId, out var material)) return;
            Object.Destroy(material);
        }

        public void Unregister(TextureResourceId textureResourceId)
        {
            if (!_indexes.Remove(textureResourceId, out var content)) return;

            _batchId2Id.Remove(content.Opaque);
            _batchId2Id.Remove(content.Transparent);
            Release(content.Texture, content.Opaque, content.Transparent);
        }

        public void Unregister(BatchMaterialID batchMaterialId)
        {
            if (!_batchId2Id.TryGetValue(batchMaterialId, out var textureResourceId)) return;
            Unregister(textureResourceId);
        }

        public void Clear()
        {
            if (_entitiesGraphicsSystem.World != null)
            {
                foreach (var pair in _materialsByTexture.Values)
                {
                    _entitiesGraphicsSystem.UnregisterMaterial(pair.Opaque);
                    _entitiesGraphicsSystem.UnregisterMaterial(pair.Transparent);
                }
            }

            // Walked over _materials, not _materialsByTexture: a null-texture pair is only in the former.
            foreach (var material in _materials.Values)
                Object.Destroy(material);

            _materials.Clear();
            _materialsByTexture.Clear();
            _indexes.Clear();
            _batchId2Id.Clear();
        }
    }
}