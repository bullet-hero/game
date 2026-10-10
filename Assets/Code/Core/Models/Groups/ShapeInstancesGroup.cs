using System;
using System.Linq;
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
        // Two ShapeId maps, because a ShapeObject answers two independent questions with the same
        // kind of value: Shapes is what it draws, Colliders is what it hits. Neither derives from
        // the other - see ShapeObject in the SDK.

        public NativeHashMap<ObjectId, ShapeId> Shapes;
        public NativeHashMap<ObjectId, ShapeId> Colliders;

        public NativeHashMap<ObjectId, TextureResourceId> Textures;

        // Splitting this into Color4KeyState and Color4X4KeyState maps was measured and NOT taken, and must
        // be split by ColorType if ever: CornerStride gives one random colour four rolls. Numbers:
        // LEVEL_PLAYBACK.md
        public NativeListedHashMap<ObjectId, Color4X4KeyState> ColorStates;
        public NativeListedHashMap<ObjectId, Float4KeyState> UVStates;

        /// <summary> Per-object opaque verdict (ShapeShaderResolver). An edit of colour, UV, texture or
        /// ShaderType must call ResolveShader: an object's pool is fixed for its lifetime. </summary>
        public NativeHashMap<ObjectId, bool> Shaders;

        // Geometry is keyed by SHAPE, appearance by TEXTURE; game presets and level resources land in one
        // map, and a shape with no registered mesh is simply not drawn.

        /// <summary> Baked or runtime-built mesh per shape id. </summary>
        public NativeHashMap<ShapeId, int> ShapeId2MeshId;

        public NativeHashMap<TextureResourceId, int> ResourceId2MaterialId;
        public NativeHashMap<TextureResourceId, int> ResourceId2MaterialIdOpaque;
        public NativeHashMap<TextureResourceId, float4> ResourceId2DefaultUV;

        /// <summary> Is this texture's art fully opaque? Only when its format has no alpha; one that has
        /// it is not scanned (a CPU read of every texture), so it is conservatively not opaque. </summary>
        public NativeHashMap<TextureResourceId, bool> ResourceId2TextureOpaque;

        // Updates an EXISTING entry and adds none: an object in a Prefab template has no LevelState entry,
        // and an editor resync reaches this with such an object routinely.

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

            Shapes.Add(shapeObject.ObjectId, shapeObject.ShapeId);
            Colliders.Add(shapeObject.ObjectId, shapeObject.ColliderId);
            Textures.Add(shapeObject.ObjectId, shapeObject.TextureResourceId);
            ColorStates.AddRange(shapeObject.ObjectId, color4X4States, shapeObject.Colors.Count);
            UVStates.AddRange(shapeObject.ObjectId, uvStates, shapeObject.UVs.Count);
        }

        // An inframe object has no ShapeObject, so the caller states the verdict: transparent by default
        // (overlays draw on alpha). colliderId has no default on purpose: an overlay with a hitbox would kill
        // the player.

        /// <summary> Adds one inframe object with a single flat colour. </summary>
        public void AddInframe(ObjectId objectId, ShapeId shapeId, ShapeId colliderId,
            TextureResourceId textureResourceId, float4 color, bool opaque = false)
        {
            Shaders.Add(objectId, opaque);
            Shapes.Add(objectId, shapeId);
            Colliders.Add(objectId, colliderId);
            Textures.Add(objectId, textureResourceId);
            var colorState = Color4X4KeyState.GetDefault(color);
            ColorStates.Add(objectId, colorState);
            UVStates.AddRange(objectId);
        }

        /// <summary> Adds one inframe object with a per-corner colour matrix. </summary>
        public void AddInframe(ObjectId objectId, ShapeId shapeId, ShapeId colliderId,
            TextureResourceId textureResourceId, float4x4 colors, bool opaque = false)
        {
            Shaders.Add(objectId, opaque);
            Shapes.Add(objectId, shapeId);
            Colliders.Add(objectId, colliderId);
            Textures.Add(objectId, textureResourceId);
            var colorState = Color4X4KeyState.GetDefault(colors);
            ColorStates.Add(objectId, colorState);
            UVStates.AddRange(objectId);
        }

        /// <summary> Repoints an existing inframe object at another shape. An overlay pool reuses one
        /// slot for whatever object it is drawing this tick, and its shape is the part that changes -
        /// the collider view draws a different ColliderId through the same slot every frame. </summary>
        public void SetInframeShape(ObjectId objectId, ShapeId shapeId)
        {
            if (!Shapes.ContainsKey(objectId)) return;
            Shapes[objectId] = shapeId;
        }

        /// <summary> Repoints an existing inframe object at another hitbox, leaving what it draws
        /// alone - the two ids move independently, exactly as they do on a ShapeObject. </summary>
        public void SetInframeCollider(ObjectId objectId, ShapeId colliderId)
        {
            if (!Colliders.ContainsKey(objectId)) return;
            Colliders[objectId] = colliderId;
        }

        // Writes element ZERO: an inframe object holds exactly one keyframe per field (see AddInframe). A
        // colour that CHANGES over time is driven from outside, a frame at a time.

        /// <summary> Recolours an existing inframe object, leaving everything else alone. </summary>
        public void SetInframeColor(ObjectId objectId, float4 color)
        {
            if (!ColorStates.ContainsKey(objectId)) return;
            ColorStates.SetElement(objectId, 0, Color4X4KeyState.GetDefault(color));
        }

        public void Remove(ObjectId objectId)
        {
            Shaders.Remove(objectId);
            Shapes.Remove(objectId);
            Colliders.Remove(objectId);
            Textures.Remove(objectId);
            ColorStates.Remove(objectId);
            UVStates.Remove(objectId);
        }

        public void AddUserDefined(LevelResources levelResources, TextureRegistry textureRegistry,
            ShapeMeshRegistry shapeMeshRegistry)
        {
            foreach (var textureResourceId in levelResources.Textures.Keys)
                AddTexture(textureResourceId, textureRegistry);

            foreach (var shapeId in levelResources.CompositeShapes.Keys)
                AddShape(shapeId, shapeMeshRegistry);
        }

        public void AddGameDefined(GameResources gameResources, TextureRegistry textureRegistry,
            ShapeMeshRegistry shapeMeshRegistry)
        {
            // The "no texture" entry is registered like any other, so a bare tinted shape resolves its
            // material through the same lookup as a textured one. It is the ONLY texture the game itself
            // contributes.
            AddTexture(TextureResourceId.Null, textureRegistry);

            var presets = gameResources.ShapePresets;
            if (presets == null) return;

            foreach (var entry in presets.Entries)
            {
                if (entry == null) continue;
                AddShape(entry.ShapeId, shapeMeshRegistry);
            }
        }

        public void RemoveUserDefined(LevelResources levelResources)
        {
            foreach (var textureResourceId in levelResources.Textures.Keys)
                RemoveTexture(textureResourceId);

            foreach (var shapeId in levelResources.CompositeShapes.Keys)
                RemoveShape(shapeId);
        }

        public void RemoveGameDefined(GameResources gameResources)
        {
            RemoveTexture(TextureResourceId.Null);

            var presets = gameResources.ShapePresets;
            if (presets == null) return;

            foreach (var entry in presets.Entries)
            {
                if (entry == null) continue;
                RemoveShape(entry.ShapeId);
            }
        }

        public void ClearTextures()
        {
            ResourceId2MaterialId.Clear();
            ResourceId2MaterialIdOpaque.Clear();
            ResourceId2DefaultUV.Clear();
            ResourceId2TextureOpaque.Clear();
            ShapeId2MeshId.Clear();
        }

        public void AddTexture(TextureResourceId textureResourceId, TextureRegistry textureRegistry)
        {
            if (!textureRegistry.Indexes.TryGetValue(textureResourceId, out var entry)) return;
            ResourceId2MaterialId.Add(textureResourceId, (int)entry.Transparent.value);
            ResourceId2MaterialIdOpaque.Add(textureResourceId, (int)entry.Opaque.value);
            ResourceId2DefaultUV.Add(textureResourceId, entry.UV);
            ResourceId2TextureOpaque.Add(textureResourceId, IsFormatOpaque(entry.Texture));
        }

        // Updates an EXISTING entry and adds none, like the opacity write: a failed load has no entry and the
        // indexer would mint a UV for an id nothing renders. Separate from AddTexture: the mapping moved.
        public void SetTextureUV(TextureResourceId textureResourceId, float4 uv)
        {
            if (!ResourceId2DefaultUV.ContainsKey(textureResourceId)) return;
            ResourceId2DefaultUV[textureResourceId] = uv;
        }

        // Incremental single-resource counterpart to AddTexture above.
        public void RemoveTexture(TextureResourceId textureResourceId)
        {
            ResourceId2MaterialId.Remove(textureResourceId);
            ResourceId2MaterialIdOpaque.Remove(textureResourceId);
            ResourceId2DefaultUV.Remove(textureResourceId);
            ResourceId2TextureOpaque.Remove(textureResourceId);
        }

        // What lets the editor add or edit a shape on an open level. Written through the indexer, not Add: a
        // resync re-registers an id that is already present.

        public void AddShape(ShapeId shapeId, ShapeMeshRegistry shapeMeshRegistry)
        {
            if (!shapeId.IsEnabled()) return;
            if (!shapeMeshRegistry.TryGetMeshId(shapeId, out var meshId)) return;
            ShapeId2MeshId[shapeId] = meshId;
        }

        public void UpdateShape(ShapeId shapeId, ShapeMeshRegistry shapeMeshRegistry)
        {
            RemoveShape(shapeId);
            AddShape(shapeId, shapeMeshRegistry);
        }

        public void RemoveShape(ShapeId shapeId)
        {
            ShapeId2MeshId.Remove(shapeId);
        }

        /// <summary> The one opacity question a user texture answers for free: a format with no
        /// alpha channel cannot be transparent anywhere. The "no image" entry has no texture at all,
        /// so nothing can make it transparent either - it counts as opaque. </summary>
        private static bool IsFormatOpaque(Texture texture)
            => texture == null || !GraphicsFormatUtility.HasAlphaChannel(texture.graphicsFormat);

        // textureCapacity comes from ResourceSettings.InitialDefinedTextures: with the preset tier gone the
        // maps start with one entry (Null) and grow with what the level brings.
        public ShapeInstancesGroup(int instancesCapacity, int keyframesCapacity, int textureCapacity,
            int shapeCapacity)
        {
            Shapes = new NativeHashMap<ObjectId, ShapeId>(instancesCapacity, Allocator.Persistent);
            Colliders = new NativeHashMap<ObjectId, ShapeId>(instancesCapacity, Allocator.Persistent);
            Textures = new NativeHashMap<ObjectId, TextureResourceId>(instancesCapacity, Allocator.Persistent);
            ColorStates =
                new NativeListedHashMap<ObjectId, Color4X4KeyState>(instancesCapacity, keyframesCapacity,
                    Allocator.Persistent);
            UVStates = new NativeListedHashMap<ObjectId, Float4KeyState>(instancesCapacity, keyframesCapacity,
                Allocator.Persistent);

            Shaders = new NativeHashMap<ObjectId, bool>(instancesCapacity, Allocator.Persistent);
            ShapeId2MeshId = new NativeHashMap<ShapeId, int>(shapeCapacity, Allocator.Persistent);
            ResourceId2MaterialId = new NativeHashMap<TextureResourceId, int>(textureCapacity, Allocator.Persistent);
            ResourceId2MaterialIdOpaque =
                new NativeHashMap<TextureResourceId, int>(textureCapacity, Allocator.Persistent);
            ResourceId2DefaultUV = new NativeHashMap<TextureResourceId, float4>(textureCapacity, Allocator.Persistent);
            ResourceId2TextureOpaque =
                new NativeHashMap<TextureResourceId, bool>(textureCapacity, Allocator.Persistent);
        }

        /// <summary> Reserves what one level's SHAPE objects will occupy - the resource-keyed maps
        /// are bounded by what a level declares and are left alone, exactly as Shrink leaves them.
        /// </summary>
        public void EnsureCapacity(in LevelCapacityEstimate estimate)
        {
            var shapes = Shapes.Count + estimate.Shapes;

            RectInstancesGroup.EnsureMapCapacity(ref Shapes, shapes);
            RectInstancesGroup.EnsureMapCapacity(ref Colliders, shapes);
            RectInstancesGroup.EnsureMapCapacity(ref Textures, shapes);
            RectInstancesGroup.EnsureMapCapacity(ref Shaders, shapes);

            ColorStates.EnsureCapacity(shapes, ColorStates.TotalElements + estimate.ShapeColors);
            UVStates.EnsureCapacity(shapes, UVStates.TotalElements + estimate.ShapeUVs);
        }

        // The four resource maps are NOT trimmed: they are keyed by resource rather than by object,
        // bounded by what a level declares, and AddGameDefined refills them from the presets on every
        // level - trimming them buys kilobytes and costs the next level a rehash of the whole table.
        public void Shrink()
        {
            Shapes.TrimExcess();
            Colliders.TrimExcess();
            Textures.TrimExcess();
            Shaders.TrimExcess();

            ColorStates.TrimExcess();
            UVStates.TrimExcess();
        }

        public void Dispose()
        {
            Shapes.Dispose();
            Colliders.Dispose();
            Textures.Dispose();
            ColorStates.Dispose();
            UVStates.Dispose();

            Shaders.Dispose();
            ShapeId2MeshId.Dispose();
            ResourceId2MaterialId.Dispose();
            ResourceId2MaterialIdOpaque.Dispose();
            ResourceId2DefaultUV.Dispose();
            ResourceId2TextureOpaque.Dispose();
        }
    }
}