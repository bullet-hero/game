using BH.Core.Models.Groups;
using BH.GamePlayer.Jobs;
using BH.GamePlayer.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using Unity.Mathematics;

namespace BH.GamePlayer.Utils
{
    // THE SAME SUBSTITUTION THE EDITOR'S COLLIDER OVERLAY MAKES, done in place rather than with
    // overlay objects: a Colliders Only frame draws each level shape with its COLLIDER's mesh, the
    // Null-texture material, the default UV and one flat colour. That is correct because collider ids
    // live in the same ShapeId space as shape ids and resolve through the same ShapeId2MeshId map.
    // Collision reads ColliderIds, transforms and CompositeShapes, never meshes, so it is untouched.
    //
    // BuildIdsJob (the pool and the batch keys) and BuildInstancesJob (what is drawn) both ask these
    // helpers, which is what keeps the pool and the material in agreement - see the opaque/transparent
    // split in this assembly's CLAUDE.md.

    /// <summary> The arithmetic behind the game's Colliders Only mode. Burst-compatible. </summary>
    public static class CollidersOnlyMath
    {
        /// <summary> Below this a fill over the dark background is effectively invisible. </summary>
        public const float MinAlpha = 0.15f;

        /// <summary> The flat colour a Colliders Only fill draws with: the setting's colour, its alpha
        /// floored at MinAlpha when alpha is used, forced to 1 when it is not. </summary>
        public static float4 ResolveFill(float4 color, bool useAlpha)
            => new(color.xyz, useAlpha ? math.max(color.w, MinAlpha) : 1f);

        /// <summary> The collider's own mesh, or 0 (not drawn) when it has none. </summary>
        public static int GetColliderMeshId(in ShapeInstancesGroup shapes, ShapeId colliderId)
            => colliderId.IsEnabled() && shapes.ShapeId2MeshId.TryGetValue(colliderId, out var meshId) ? meshId : 0;

        /// <summary> The material a fill draws with. Forced transparency picks the transparent Null
        /// material; otherwise the object's own verdict picks, exactly as for a Null-textured shape. </summary>
        public static int GetMaterialId(in ShapeInstancesGroup shapes, ObjectId objectId, bool forceTransparent)
            => forceTransparent
                ? (shapes.ResourceId2MaterialId.TryGetValue(TextureResourceId.Null, out var id) ? id : 0)
                : BuildInstancesJob.GetMaterialId(shapes, objectId, TextureResourceId.Null);

        /// <summary> Capacity request adjusted for forced transparency: the transparent pool must hold
        /// what the opaque one would have. </summary>
        public static FrameCapacities ForForcedTransparency(FrameCapacities requested) => new(
            requested.Instances, requested.ShapesOpaque, requested.ShapesOpaque + requested.ShapesTransparent,
            requested.Effects, requested.Texts, requested.Tracks);
    }
}