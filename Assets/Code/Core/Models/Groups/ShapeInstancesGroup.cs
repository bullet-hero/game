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

        // Splittable into two maps - Color4KeyState (64 B) for tracks whose ColorType is Value or
        // ThemeRef, Color4X4KeyState (160 B) only for per-corner and random ones, picked per object
        // at build time. Measured on the 55k-object level: 93 626 colour keyframes, ALL of them the
        // uniform variant, 14.3 MB against 5.7 MB. The win is disputed and it is not taken: the level's
        // whole native footprint measured 17.6 MB, so this saves ~5 MB for a branch in BuildInstancesJob
        // and a second path through every colour writer. Split by ColorType, never by "the four values
        // look equal" - CornerStride gives one random colour four independent rolls.
        public NativeListedHashMap<ObjectId, Color4X4KeyState> ColorStates;
        public NativeListedHashMap<ObjectId, Float4KeyState> UVStates;

        /// <summary> Per-object opaque verdict - see ShapeShaderResolver. Written here rather than
        /// derived per frame because the pool an object lives in is fixed for its whole lifetime,
        /// and the value cannot change without a level edit. An edit therefore has to say so:
        /// ResolveShader is what every editor operation touching colour/UV/texture/ShaderType calls
        /// to keep this current. </summary>
        public NativeHashMap<ObjectId, bool> Shaders;

        // Geometry is keyed by SHAPE and appearance by TEXTURE, and that separation is the point of
        // the split: a triangle mesh painted with a user's PNG is now expressible, where before the
        // mesh was implied by the texture and the two could never disagree. Both tiers (game
        // presets, level resources) land in the same map, so nothing downstream knows which is
        // which - and a shape with no registered mesh is simply not drawn.

        /// <summary> Baked or runtime-built mesh per shape id. </summary>
        public NativeHashMap<ShapeId, int> ShapeId2MeshId;

        public NativeHashMap<TextureResourceId, int> ResourceId2MaterialId;
        public NativeHashMap<TextureResourceId, int> ResourceId2MaterialIdOpaque;
        public NativeHashMap<TextureResourceId, float4> ResourceId2DefaultUV;

        /// <summary> Is this texture's art fully opaque? Every texture here is a level's own now
        /// (or the "no image" entry), and one answers yes only when its format carries no alpha
        /// channel at all - the built-in atlas that used to answer from a bake is gone. A format that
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

            Shapes.Add(shapeObject.ObjectId, shapeObject.ShapeId);
            Colliders.Add(shapeObject.ObjectId, shapeObject.ColliderId);
            Textures.Add(shapeObject.ObjectId, shapeObject.TextureResourceId);
            ColorStates.AddRange(shapeObject.ObjectId, color4X4States, shapeObject.Colors.Count);
            UVStates.AddRange(shapeObject.ObjectId, uvStates, shapeObject.UVs.Count);
        }

        // An inframe object carries no ShapeObject to resolve a verdict from, so the caller states
        // it. The default is transparent because that is what every editor overlay needs - gizmo
        // handles, selection borders and marching ants are all drawn on alpha - and a caller that
        // asks for opaque is asserting the same thing ShapeShaderResolver would have to prove:
        // every alpha it draws with is 1. Nothing re-checks that here.
        //
        // colliderId has no default on purpose: an overlay that silently gained a hitbox kills the
        // player with a gizmo handle, so every caller states it and every overlay says ShapeId.Null.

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

        // The third of the pair above, and it writes element ZERO rather than a range: an inframe
        // object holds exactly one keyframe per field (see AddInframe), so there is nothing to
        // interpolate and the single flat colour is the whole track. A caller that wants a colour to
        // CHANGE over time drives it from the outside, one frame at a time - which is what the menu
        // arena's fade in and out is.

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
            // The "no texture" entry is registered like any other, so an object drawing a bare
            // tinted shape - every editor overlay, most of the avatar - resolves its material
            // through exactly the same lookup a textured object does. It is also the ONLY texture
            // the game itself contributes now: the atlas presets that used to be added here were
            // the built-in shapes, and those come through the shape library below as geometry.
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

        // Updates an EXISTING entry and adds none, same rule as the opacity write above: a texture
        // whose load failed has no entry here, and writing through the indexer would mint a default
        // UV for an id nothing renders. Separate from AddTexture because the material pair has not
        // moved - only the mapping did (see TextureRegistry.SetTextureUV).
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

        // The shape counterparts of AddTexture/RemoveTexture, and what lets the in-game editor add
        // or edit a shape on an already-open level: a mesh registered after load reaches the render
        // path only through this map. Written through the indexer rather than Add, since a resync
        // re-registers an id that is already present.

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

        // textureCapacity used to be GameResources.TexturePresetsCount - the 80 atlas cells that were
        // added at construction and made the real starting size of the four ResourceId2* maps. With
        // the preset tier gone those maps start with one entry (Null) and grow with whatever textures
        // the level itself brings, so the number now comes from ResourceSettings.InitialDefinedTextures.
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