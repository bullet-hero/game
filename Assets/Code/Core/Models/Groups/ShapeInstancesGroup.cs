using System;
using System.Linq;
using BH.Core.Models.Instances;
using BH.Core.Models.KeyStates;
using BH.Core.Services.Registries;
using BH.Core.Utils;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Models.Resources;
using BH.Shared.Collections;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace BH.Core.Models.Groups
{
    public struct ShapeInstancesGroup : IDisposable
    {
        public NativeHashMap<ObjectId, TextureResourceId> Textures;
        public NativeHashMap<ObjectId, ColliderId> Colliders;
        public NativeListedHashMap<ObjectId, Color4X4KeyState> ColorStates;
        public NativeListedHashMap<ObjectId, Float4KeyState> UVStates;
        
        // Four maps keyed by the same texture resource id, because that one integer is what the
        // whole render path resolves from: which material (per render path), which baked mesh,
        // which atlas rect, and whether the art in it is opaque. Anything without baked geometry -
        // every user-imported image - resolves to the shared quad, which is why the quad path never
        // goes away.

        /// <summary> Per-object opaque verdict - see ShapeShaderResolver. Written here rather than
        /// derived per frame because the pool an object lives in is fixed for its whole lifetime,
        /// and the value cannot change without a level edit. An edit therefore has to say so:
        /// ResolveShader is what every editor operation touching colour/UV/texture/ShaderType calls
        /// to keep this current. </summary>
        public NativeHashMap<ObjectId, bool> Shaders;

        public NativeHashMap<TextureResourceId, int> ResourceId2MaterialId;
        public NativeHashMap<TextureResourceId, int> ResourceId2MaterialIdOpaque;
        public NativeHashMap<TextureResourceId, int> ResourceId2MeshId;
        public NativeHashMap<TextureResourceId, float4> ResourceId2DefaultUV;

        /// <summary> Is this texture's art fully opaque? Built-ins answer from the bake; a user
        /// image answers yes only when its format carries no alpha channel at all. A format that
        /// HAS alpha is not scanned - that would mean a CPU read of every user texture at load -
        /// so such an image is conservatively not opaque, which costs it early-Z and nothing else.
        /// Lives here rather than being looked up from GameResources so the verdict is computable
        /// from LevelState alone, which is all a LevelEditorOperation ever sees. </summary>
        public NativeHashMap<TextureResourceId, bool> ResourceId2TextureOpaque;

        // Updates an EXISTING entry and adds none. An object living in a Prefab template has no
        // LevelState entry of its own - only a placement's materialized copy does - and an editor
        // resync reaches this with such an object routinely. Writing through the indexer regardless
        // would mint a verdict for an id nothing renders, which nothing would ever remove.

        /// <summary> Recomputes an object's opaque verdict from its current authored data. No-op
        /// for an object this state knows nothing about. </summary>
        public void ResolveShader(ShapeObject shapeObject, in NativeHashMap<ThemeId, ThemeMatrix> themes)
        {
            if (shapeObject == null || !Shaders.ContainsKey(shapeObject.ObjectId)) return;
            Shaders[shapeObject.ObjectId] = ResolveOpaque(shapeObject, themes);
        }
        private bool ResolveOpaque(ShapeObject shapeObject, in NativeHashMap<ThemeId, ThemeMatrix> themes)
        {
            var textureOpaque = ResourceId2TextureOpaque.TryGetValue(shapeObject.TextureResourceId, out var opaque)
                                && opaque;
            return ShapeShaderResolver.ResolveOpaque(shapeObject, textureOpaque, themes);
        }

        public void AddDefault(ShapeObject shapeObject, int framerate, in NativeHashMap<ThemeId, ThemeMatrix> themes)
        {
            Shaders.Add(shapeObject.ObjectId, ResolveOpaque(shapeObject, themes));

            var color4X4States = shapeObject.Colors
                .Select(color => new Color4X4KeyState(color, framerate));
            var uvStates = shapeObject.UVs
                .Select(uv => new Float4KeyState(uv, framerate));
            
            Textures.Add(shapeObject.ObjectId, shapeObject.TextureResourceId);
            Colliders.Add(shapeObject.ObjectId, shapeObject.ColliderId);
            ColorStates.AddRange(shapeObject.ObjectId, color4X4States, shapeObject.Colors.Count);
            UVStates.AddRange(shapeObject.ObjectId, uvStates, shapeObject.UVs.Count);
        }
        // An inframe object carries no ShapeObject to resolve a verdict from, so the caller states
        // it. The default is transparent because that is what every editor overlay needs - gizmo
        // handles, selection borders and marching ants are all drawn on alpha - and a caller that
        // asks for opaque is asserting the same thing ShapeShaderResolver would have to prove:
        // every alpha it draws with is 1. Nothing re-checks that here.

        /// <summary> Adds one editor/menu-owned object with a single flat colour. </summary>
        public void AddInframe(ObjectId objectId, TextureResourceId textureResourceId, float4 color,
            bool opaque = false)
        {
            Shaders.Add(objectId, opaque);
            Textures.Add(objectId, textureResourceId);
            Colliders.Add(objectId, ColliderId.Null); // collision supported only for core textures
            var colorState = Color4X4KeyState.GetDefault(color);
            ColorStates.Add(objectId, colorState);
            UVStates.AddRange(objectId);
        }
        /// <summary> Adds one editor/menu-owned object with a per-corner colour matrix. </summary>
        public void AddInframe(ObjectId objectId, TextureResourceId textureResourceId, float4x4 colors,
            bool opaque = false)
        {
            Shaders.Add(objectId, opaque);
            Textures.Add(objectId, textureResourceId);
            Colliders.Add(objectId, ColliderId.Null); // collision supported only for core textures
            var colorState = Color4X4KeyState.GetDefault(colors);
            ColorStates.Add(objectId, colorState);
            UVStates.AddRange(objectId);
        }
        public void Remove(ObjectId objectId)
        {
            Shaders.Remove(objectId);
            Textures.Remove(objectId);
            Colliders.Remove(objectId);
            ColorStates.Remove(objectId);
            UVStates.Remove(objectId);
        }

        public void AddUserDefined(LevelResources levelResources, TextureRegistry textureRegistry,
            ShapeMeshRegistry shapeMeshRegistry)
        {
            foreach (var textureResourceId in levelResources.Textures.Keys)
                AddTexture(textureResourceId, textureRegistry, shapeMeshRegistry);
        }
        public void AddGameDefined(GameResources gameResources, TextureRegistry textureRegistry,
            ShapeMeshRegistry shapeMeshRegistry)
        {
            for (var textureResourceIndex = 0; textureResourceIndex < gameResources.TexturePresetsCount; textureResourceIndex++)
            {
                var textureResourceId = GameResources.GetTextureResourceId(textureResourceIndex);
                var materialId = textureRegistry.GetBatchMaterialID(textureResourceId, false);
                var materialIdOpaque = textureRegistry.GetBatchMaterialID(textureResourceId, true);
                var defaultUV = textureRegistry.GetTextureUV(textureResourceId);
                ResourceId2MaterialId.Add(textureResourceId, (int)materialId.value);
                ResourceId2MaterialIdOpaque.Add(textureResourceId, (int)materialIdOpaque.value);
                ResourceId2MeshId.Add(textureResourceId, shapeMeshRegistry.GetMeshId(textureResourceId));
                ResourceId2DefaultUV.Add(textureResourceId, defaultUV);
                ResourceId2TextureOpaque.Add(textureResourceId, gameResources.ShapeMeshes != null
                    && gameResources.ShapeMeshes.IsTextureOpaque(textureResourceIndex));
            }
        }
        public void RemoveUserDefined(LevelResources levelResources)
        {
            foreach (var textureResourceId in levelResources.Textures.Keys)
                RemoveTexture(textureResourceId);
        }
        public void RemoveGameDefined(GameResources gameResources)
        {
            for (var textureResourceIndex = 0; textureResourceIndex < gameResources.TexturePresetsCount; textureResourceIndex++)
            {
                var textureResourceId = GameResources.GetTextureResourceId(textureResourceIndex);
                ResourceId2MaterialId.Remove(textureResourceId);
                ResourceId2MaterialIdOpaque.Remove(textureResourceId);
                ResourceId2MeshId.Remove(textureResourceId);
                ResourceId2DefaultUV.Remove(textureResourceId);
                ResourceId2TextureOpaque.Remove(textureResourceId);
            }
        }
        public void ClearTextures()
        {
            ResourceId2MaterialId.Clear();
            ResourceId2MaterialIdOpaque.Clear();
            ResourceId2MeshId.Clear();
            ResourceId2DefaultUV.Clear();
            ResourceId2TextureOpaque.Clear();
        }

        public void AddTexture(TextureResourceId textureResourceId, TextureRegistry textureRegistry,
            ShapeMeshRegistry shapeMeshRegistry)
        {
            if (!textureRegistry.Indexes.TryGetValue(textureResourceId, out var entry)) return;
            ResourceId2MaterialId.Add(textureResourceId, (int)entry.Transparent.value);
            ResourceId2MaterialIdOpaque.Add(textureResourceId, (int)entry.Opaque.value);
            ResourceId2MeshId.Add(textureResourceId, shapeMeshRegistry.GetMeshId(textureResourceId));
            ResourceId2DefaultUV.Add(textureResourceId, entry.UV);
            ResourceId2TextureOpaque.Add(textureResourceId, IsFormatOpaque(entry.Texture));
        }
        // Incremental single-resource counterpart to AddTexture above.
        public void RemoveTexture(TextureResourceId textureResourceId)
        {
            ResourceId2MaterialId.Remove(textureResourceId);
            ResourceId2MaterialIdOpaque.Remove(textureResourceId);
            ResourceId2MeshId.Remove(textureResourceId);
            ResourceId2DefaultUV.Remove(textureResourceId);
            ResourceId2TextureOpaque.Remove(textureResourceId);
        }

        /// <summary> The one opacity question a user texture answers for free: a format with no
        /// alpha channel cannot be transparent anywhere. Anything else answers no. </summary>
        private static bool IsFormatOpaque(Texture texture)
            => texture != null && !GraphicsFormatUtility.HasAlphaChannel(texture.graphicsFormat);

        public ShapeInstancesGroup(int instancesCapacity, int keyframesCapacity, int texturePresetsCount)
        {
            Textures = new NativeHashMap<ObjectId, TextureResourceId>(instancesCapacity, Allocator.Persistent);
            Colliders = new NativeHashMap<ObjectId, ColliderId>(instancesCapacity, Allocator.Persistent);
            ColorStates = new NativeListedHashMap<ObjectId, Color4X4KeyState>(instancesCapacity, keyframesCapacity, Allocator.Persistent);
            UVStates = new NativeListedHashMap<ObjectId, Float4KeyState>(instancesCapacity, keyframesCapacity, Allocator.Persistent);
            
            Shaders = new NativeHashMap<ObjectId, bool>(instancesCapacity, Allocator.Persistent);
            ResourceId2MaterialId = new NativeHashMap<TextureResourceId, int>(texturePresetsCount, Allocator.Persistent);
            ResourceId2MaterialIdOpaque = new NativeHashMap<TextureResourceId, int>(texturePresetsCount, Allocator.Persistent);
            ResourceId2MeshId = new NativeHashMap<TextureResourceId, int>(texturePresetsCount, Allocator.Persistent);
            ResourceId2DefaultUV = new NativeHashMap<TextureResourceId, float4>(texturePresetsCount, Allocator.Persistent);
            ResourceId2TextureOpaque = new NativeHashMap<TextureResourceId, bool>(texturePresetsCount, Allocator.Persistent);
        }
        public void Dispose()
        {
            Textures.Dispose();
            Colliders.Dispose();
            ColorStates.Dispose();
            UVStates.Dispose();
            
            Shaders.Dispose();
            ResourceId2MaterialId.Dispose();
            ResourceId2MaterialIdOpaque.Dispose();
            ResourceId2MeshId.Dispose();
            ResourceId2DefaultUV.Dispose();
            ResourceId2TextureOpaque.Dispose();
        }
    }
}