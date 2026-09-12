using BH.SDK;
using BH.Shared;
using BH.SDK.Transforms;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Utils
{
    /// <summary>
    /// The arithmetic behind both collider overlays (SelectionColliderOverlayService, the per-object
    /// one, and ColliderOverlayService, the global mode) - kept out of them so it is testable without
    /// a LevelState, exactly like GridMath is for the viewport grid.
    ///
    /// Two things here are decisions rather than details.
    ///
    /// The overlay's transform is the target object's OWN global transform with nothing but the layer
    /// replaced. That is only correct because collision and rendering now share one mapping
    /// (CollisionUtils.LocalToGlobal, which is derived from RectTransform2D.GetRootMatrix) - a fill
    /// drawn with the object's transform therefore lands exactly where the collider is tested. Before
    /// that fix the overlay would have needed a transform of its own, and any such conversion is a
    /// second place for the two to drift apart. There is no conversion here on purpose.
    ///
    /// The HUE is a constant rather than a setting. A hitbox means one thing, an author has no reason
    /// to recolour it, and a colour field on an asset is a way for it to end up invisible. Only the
    /// opacity is tunable (GameEditorSettings.Selection.ColliderOpacitySelection / ColliderOpacityView).
    /// </summary>
    public static class ColliderOverlayMath
    {
        /// <summary> Red, because the overwhelming majority of colliders in this game kill the
        /// player, and it is the one hue level content rarely competes with at this alpha. </summary>
        private static readonly float3 Hue = new(1f, 0.25f, 0.2f);

        // NO MARGIN ANY MORE, and the constant stays only to say so. It was 1.25 because 31 of the
        // 80 shipped presets reached outside their own rect, out to roughly 0.58, so culling on the
        // rect alone dropped objects whose collider still poked into the viewport. Every built-in
        // shape is AABB-centred now and provably inside [-0.5, 0.5] (the generator audits it, and
        // ShapeGeometryUtils.Sanitize clamps a level's own geometry into the same box), so the rect
        // IS the bound and padding it only draws overlays nobody can see.
        private const float ShapeBoundsMargin = 1f;

        /// <summary> The overlay's colour: the fixed hue at the caller's opacity. </summary>
        public static float4 ResolveColor(float opacity)
            => new(Hue.x, Hue.y, Hue.z, math.saturate(opacity));

        /// <summary> The transform an overlay draws its target's collider with - the target's own,
        /// lifted onto the overlay band. </summary>
        public static RectTransform2D BuildTransform(RectTransform2D target, float layer)
        {
            target.layer = layer;
            return target;
        }

        // Size stays at the default and the diameter goes into scale, so the overlay reads the same
        // way every other one here does (see GizmosShapeFactory). The drawn circle is the Circle
        // preset's polygon, while the real test is an exact CircleTriangle - so this is the player's
        // collider to within the preset's own tessellation, not to the pixel.

        /// <summary> The transform for the player's own circular collider. </summary>
        public static RectTransform2D BuildPlayerTransform(float2 position, float radius, float layer)
            => new(position, layer, defaults.rotation, TransformDefaults.Size,
                new float2(radius * 2f, radius * 2f), defaults.anchor_min, defaults.anchor_max, defaults.pivot);

        /// <summary> Could this object's collider touch what the camera is showing? Cheap and
        /// deliberately generous - see ShapeBoundsMargin. </summary>
        public static bool IsInViewport(in RectTransform2D transform, float2 cameraCenter, float2 cameraHalfSize)
        {
            GetWorldBounds(transform, out var min, out var max);

            var viewMin = cameraCenter - cameraHalfSize;
            var viewMax = cameraCenter + cameraHalfSize;

            return max.x >= viewMin.x && min.x <= viewMax.x
                && max.y >= viewMin.y && min.y <= viewMax.y;
        }

        // The same corners CollisionUtils.GetAABB walks, without its NativeArray: this runs per
        // object per tick with the global mode on, and a Temp allocation per call at that rate is
        // the kind of cost an overlay is not allowed to have.

        /// <summary> World-space bounds of the object's rect, grown by the shape margin. </summary>
        public static void GetWorldBounds(in RectTransform2D transform, out float2 min, out float2 max)
        {
            var size = transform.size * ShapeBoundsMargin;
            var offset = -transform.pivot * size;

            math.sincos(transform.rotation, out var sin, out var cos);

            min = new float2(float.PositiveInfinity);
            max = new float2(float.NegativeInfinity);

            Accumulate(offset, transform, sin, cos, ref min, ref max);
            Accumulate(new float2(offset.x, offset.y + size.y), transform, sin, cos, ref min, ref max);
            Accumulate(offset + size, transform, sin, cos, ref min, ref max);
            Accumulate(new float2(offset.x + size.x, offset.y), transform, sin, cos, ref min, ref max);
        }

        private static void Accumulate(float2 corner, in RectTransform2D transform, float sin, float cos,
            ref float2 min, ref float2 max)
        {
            var world = (corner * transform.scale).RotateVectorFast(sin, cos) + transform.position;
            min = math.min(min, world);
            max = math.max(max, world);
        }
    }
}
