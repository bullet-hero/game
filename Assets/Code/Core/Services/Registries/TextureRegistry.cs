using System.Collections.Generic;
using BH.SDK.Models.Primitives.Resources;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace BH.Core.Services.Registries
{
    // Materials are keyed by TEXTURE, not by texture resource id. That collapsed the 80 built-in
    // presets - all of them cells of one shared atlas - into a single material pair, since the only
    // thing the per-preset clones varied was mainTextureScale/mainTextureOffset, already delivered
    // per instance through _BaseMap_ST (URPMaterialPropertyBaseMapUV). Those presets are gone
    // entirely now (they were the built-in shapes, and a shape is geometry), so what the keying buys
    // today is a level packing several of its own images into one file. Distinct textures still get
    // their own pair, because a Texture genuinely cannot be set per instance in a DOTS-instanced
    // batch.
    //
    // A pair, not a material: an object picks its render path per object (ShaderType), and render
    // state comes from the material, so each texture needs an opaque and a transparent variant. Both
    // are refcounted against the texture - unregistering one resource id must not pull a shared
    // texture out from under the ids still on it.

    public class TextureRegistry
    {
        private readonly Dictionary<TextureResourceId, (BatchMaterialID Opaque, BatchMaterialID Transparent, Texture
            Texture, float4 UV)> _indexes;

        private readonly Dictionary<BatchMaterialID, TextureResourceId> _batchId2Id;

        private readonly Dictionary<Texture, (BatchMaterialID Opaque, BatchMaterialID Transparent, int RefCount)>
            _materialsByTexture;

        // UNREGISTERING A MATERIAL IS NOT DESTROYING IT. EntitiesGraphicsSystem takes a Material and
        // hands back an id; unregistering only drops its own reference, and the UnityEngine.Object
        // this class created with `new Material(...)` stays alive for the rest of the session with
        // nothing pointing at it. Two per texture per level opened, forever, and the leak is
        // invisible because every id involved is correctly recycled.
        //
        // Keyed by id rather than by texture on purpose: Acquire builds a pair for a NULL texture
        // too and stores nothing in _materialsByTexture, so a map keyed the other way would keep
        // leaking exactly the pairs nothing else can reach.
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

        // A user-defined texture whose file failed to load never reaches this registry at all
        // (RegistryManager.LoadTexturesAsync skips it and keeps the level open), while the level
        // model still references its id from every object that used it. So a miss here is ordinary
        // content rather than a broken invariant, and anything reading an id that came out of a
        // LEVEL - as opposed to out of GameResources - has to take the Try variant.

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

        // "No texture" is a real, registrable resource here rather than a special case downstream.
        // Every editor overlay and most of the avatar draw a bare tinted shape, and the split of
        // geometry from image made that the ordinary case rather than an exotic one - so it resolves
        // a material through the same lookup a textured object does. Acquire already tolerates a
        // null texture (the material simply has no mainTexture), and the full-cell UV is what a
        // shape covering its own box wants.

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

        // THE ONE FIELD OF A TEXTURE RESOURCE THAT IS NOT A LOAD INPUT, so it is the one that may be
        // changed without a reimport. Kind/Alpha/Sampling/Compression/Wrap all decide how the pixels
        // are decoded and uploaded, and the editor routes every one of them back through
        // TextureDecoder precisely so there is a single writer. A UV rect writes nothing on the
        // Texture at all - it is the default mapping this registry itself hands out - so the single
        // writer here IS this class, and re-reading the file to change four floats would be work for
        // nothing. The material pair is untouched, so nothing re-registers and no BatchMaterialID
        // moves; the caller re-syncs LevelState's own copy (ShapeInstancesGroup.SetTextureUV).
        //
        // A resource that is not registered is silently ignored: an image whose load failed has no
        // entry, and its author is still allowed to edit the number.

        /// <summary> Replaces a registered texture's default UV rect in place. </summary>
        public void SetTextureUV(TextureResourceId textureResourceId, float4 uv)
        {
            if (!_indexes.TryGetValue(textureResourceId, out var entry)) return;
            _indexes[textureResourceId] = (entry.Opaque, entry.Transparent, entry.Texture, uv);
        }

        // The reverse map deliberately keeps only the LAST resource id registered against a shared
        // pair. It exists for editor lookups off a material, and with the atlas shared by 80 presets
        // there is no single right answer any more - the UV rect is what identifies a preset now, not
        // the material. Nothing on the render path reads it.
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

            // Walked over _materials rather than over _materialsByTexture, which is what the
            // unregister loop above can afford to do and this cannot: a pair built for a NULL
            // texture never entered that map, so clearing off it would destroy everything except
            // the pairs nothing else in the process can still reach.
            foreach (var material in _materials.Values)
                Object.Destroy(material);

            _materials.Clear();
            _materialsByTexture.Clear();
            _indexes.Clear();
            _batchId2Id.Clear();
        }
    }
}