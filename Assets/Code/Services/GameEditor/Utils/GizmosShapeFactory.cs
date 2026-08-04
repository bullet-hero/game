using BH.Shared;
using BH.Shared.Transforms;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Utils
{
    /// <summary>
    /// Builds the local (parented-to-the-selected-object) RectTransform2D shapes for every gizmo
    /// handle piece. Each mode's geometry constants live in their own region here, on purpose - so
    /// tuning e.g. the Position arrow length never risks touching Scale's numbers. Callers
    /// (GizmosOverlayService) own which TextureResourceId/color each shape renders with; this class
    /// only ever returns a transform.
    ///
    /// Every Build method takes a `sizeMultiplier` - GizmosOverlayService computes it once per Tick
    /// from the real camera's zoom (orthographicSize) plus EditorSettings.GizmoScaleModifier, so the
    /// whole gizmo keeps a roughly constant ON-SCREEN size regardless of zoom, the same way Unity's
    /// own move/rotate/scale gizmos do.
    /// </summary>
    public static class GizmosShapeFactory
    {
        // ==================== Position (also reused by Anchors per-point / Pivot) ====================

        private const float PositionArrowLength = 1.5f;
        private const float PositionArrowThickness = 0.12f;
        private const float PositionArrowHeadSize = 0.375f; // +25% over the original 0.3
        public const float PositionCenterSize = 0.35f;

        // Assumes the Triangle texture's apex faces +Y at rotation=0 (equilateral, pivot at
        // alignment.equilateral3) - verify in the Editor once the arrowhead is visible; if it looks
        // rotated 90 degrees off, flip this to +PI/2 instead.
        private const float TriangleDefaultFacingOffsetRadians = -math.PI / 2f;

        public static RectTransform2D BuildAxisShaft(float2 origin, float2 axisDirection, float layer, float sizeMultiplier)
            => BuildShaftTransform(origin, origin + axisDirection * (PositionArrowLength * sizeMultiplier),
                PositionArrowThickness * sizeMultiplier, layer);

        public static RectTransform2D BuildAxisArrowHead(float2 origin, float2 axisDirection, float layer, float sizeMultiplier)
        {
            var tip = origin + axisDirection * (PositionArrowLength * sizeMultiplier);
            var angle = math.atan2(axisDirection.y, axisDirection.x) + TriangleDefaultFacingOffsetRadians;
            var headSize = PositionArrowHeadSize * sizeMultiplier;
            // Dimension goes into `scale`, not `size` - the real triangle collider (used for
            // hit-testing, see GizmosInputService) is scaled by RectTransform2D.scale only
            // (CollisionUtils.LocalToGlobalFast), so `size` must stay at the default (1,1) for the
            // collider to actually match the rendered quad (FullSize = size * scale either way).
            return new RectTransform2D(tip, layer, angle, defaults.size,
                new float2(headSize, headSize), defaults.anchor_min, defaults.anchor_max, alignment.equilateral3);
        }

        public static RectTransform2D BuildCenterHandle(float2 origin, float layer, float sizeMultiplier)
        {
            var size = PositionCenterSize * sizeMultiplier;
            return new RectTransform2D(origin, layer, 0f, defaults.size,
                new float2(size, size), defaults.anchor_min, defaults.anchor_max, defaults.pivot);
        }

        // ==================== Rotation ====================

        public const float RotationRingRadius = 1.2f;

        public static RectTransform2D BuildRotationRing(float2 origin, float layer, float sizeMultiplier)
        {
            var diameter = RotationRingRadius * 2f * sizeMultiplier;
            return new RectTransform2D(origin, layer, 0f, defaults.size,
                new float2(diameter, diameter), defaults.anchor_min, defaults.anchor_max, defaults.pivot);
        }

        // ==================== Scale / Size (cube tips instead of triangle heads) ====================

        private const float ScaleArrowLength = 1.2f;
        private const float ScaleShaftThickness = 0.1f;
        public const float ScaleHandleBoxSize = 0.25f;
        public const float ScaleCenterSize = 0.3f;

        public static RectTransform2D BuildScaleShaft(float2 origin, float2 axisDirection, float layer, float sizeMultiplier)
            => BuildShaftTransform(origin, origin + axisDirection * (ScaleArrowLength * sizeMultiplier),
                ScaleShaftThickness * sizeMultiplier, layer);

        public static RectTransform2D BuildScaleHandleBox(float2 origin, float2 axisDirection, float layer, float sizeMultiplier)
        {
            var tip = origin + axisDirection * (ScaleArrowLength * sizeMultiplier);
            var size = ScaleHandleBoxSize * sizeMultiplier;
            return new RectTransform2D(tip, layer, 0f, defaults.size,
                new float2(size, size), defaults.anchor_min, defaults.anchor_max, defaults.pivot);
        }

        public static RectTransform2D BuildScaleCenterHandle(float2 origin, float layer, float sizeMultiplier)
        {
            var size = ScaleCenterSize * sizeMultiplier;
            return new RectTransform2D(origin, layer, 0f, defaults.size,
                new float2(size, size), defaults.anchor_min, defaults.anchor_max, defaults.pivot);
        }

        // A shaft is a stretched Square, axis-aligned in the SAME local space as `origin`/
        // `axisDirection` (always exactly local +X or +Y for every gizmo caller here) - mirrors
        // LineChildrenData.BuildTransform's own "keep rotation at 0, swap which axis carries
        // length vs thickness" trick (see that class's doc comment: composing a ROTATED child's
        // `scale` onto a non-uniformly-scaled parent shears the strip, axis-aligned+swapped avoids
        // that). Dimension goes into `scale` (not `size`), same reasoning as BuildAxisArrowHead -
        // shafts are now hit-tested too (grabbing a shaft behaves like grabbing its head/box, see
        // GizmosInputService), so their real Square collider must actually match the rendered size.
        private static RectTransform2D BuildShaftTransform(float2 pointA, float2 pointB, float thickness, float layer)
        {
            var delta = pointB - pointA;
            var center = (pointA + pointB) * 0.5f;

            if (math.abs(delta.y) < 1e-5f)
            {
                var length = math.abs(delta.x);
                return new RectTransform2D(center, layer, 0f, defaults.size,
                    new float2(length, thickness), defaults.anchor_min, defaults.anchor_max, defaults.pivot);
            }
            if (math.abs(delta.x) < 1e-5f)
            {
                var length = math.abs(delta.y);
                return new RectTransform2D(center, layer, 0f, defaults.size,
                    new float2(thickness, length), defaults.anchor_min, defaults.anchor_max, defaults.pivot);
            }

            var diagonalLength = math.length(delta);
            var angle = math.atan2(delta.y, delta.x);
            return new RectTransform2D(center, layer, angle, defaults.size,
                new float2(diagonalLength, thickness), defaults.anchor_min, defaults.anchor_max, defaults.pivot);
        }
    }
}
