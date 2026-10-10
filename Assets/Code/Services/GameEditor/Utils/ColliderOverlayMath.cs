using BH.SDK;
using BH.SDK.Models.Values;
using BH.Shared;
using BH.SDK.Transforms;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Utils
{
    /// <summary> The arithmetic behind both collider overlays, outside them so it needs no LevelState. The
    /// overlay uses the target's OWN global transform, only the layer replaced: collision and rendering share
    /// one mapping (CollisionUtils.LocalToGlobal). The HUE is CollidersMode.Color (RGB only), opacity the
    /// editor's own. </summary>
    public static class ColliderOverlayMath
    {
        // No margin: the constant stays to say so. Every built-in shape is AABB-centred inside [-0.5, 0.5]
        // (the generator audits it, ShapeGeometryUtils.Sanitize clamps a level's own geometry), so the rect
        // IS the bound and padding only draws overlays nobody can see.
        private const float ShapeBoundsMargin = 1f;

        /// <summary> The overlay's colour: the setting's RGB at the caller's opacity - the setting's
        /// own alpha belongs to Colliders Only and is not read here. </summary>
        public static float4 ResolveColor(Color4Value color, float opacity)
            => new(color.R, color.G, color.B, math.saturate(opacity));

        /// <summary> The transform an overlay draws its target's collider with - the target's own,
        /// lifted onto the overlay band. </summary>
        public static RectTransform2D BuildTransform(RectTransform2D target, float layer)
        {
            target.layer = layer;
            return target;
        }

        // Size stays default and the diameter goes into scale, like every other overlay (GizmosShapeFactory).
        // The drawn circle is the Circle preset's polygon while the test is an exact CircleTriangle: accurate
        // to the preset's tessellation, not the pixel.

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
