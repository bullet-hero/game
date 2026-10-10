using BH.SDK;
using BH.SDK.Transforms;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Utils
{
    // Every handle is a CHILD of the selected object. `unscale` (GizmosMath.InverseScale) cancels the
    // object's scale and `frameRotation` turns a piece off the object's axes (onto the parent's, for
    // anchors); both work because Apply adds rotations and multiplies scales component-wise.

    /// <summary> Builds the local (parented-to-the-selected-object) RectTransform2D of every gizmo
    /// handle piece. Each mode keeps its own geometry constants; `sizeMultiplier` is the camera-zoom
    /// factor GizmosOverlayService computes once per Tick. </summary>
    public static class GizmosShapeFactory
    {
        // ==================== Position (also reused by Anchors per-point / Pivot) ====================

        private const float PositionArrowLength = 1.5f;
        private const float PositionArrowThickness = 0.12f;
        private const float PositionArrowHeadSize = 0.375f;
        public const float PositionCenterSize = 0.35f;

        // The Triangle shape's apex faces +Y at rotation 0, so an X arrowhead turns a quarter clockwise.
        private const float TriangleDefaultFacingOffsetRadians = -math.PI / 2f;

        public static RectTransform2D BuildAxisShaft(float2 origin, float2 axisDirection, float2 unscale,
            float layer, float sizeMultiplier, float frameRotation = 0f)
            => BuildShaftTransform(origin, axisDirection, PositionArrowLength * sizeMultiplier,
                PositionArrowThickness * sizeMultiplier, unscale, layer, frameRotation);

        /// <summary> The triangle at the arrow's tip. Its dimension goes into `scale`, the product the
        /// renderer and CollisionUtils.LocalToGlobalFast both read; the default pivot centres the
        /// triangle's box on the tip. </summary>
        public static RectTransform2D BuildAxisArrowHead(float2 origin, float2 axisDirection, float2 unscale,
            float layer, float sizeMultiplier, float frameRotation = 0f)
        {
            var tip = origin + Offset(axisDirection * (PositionArrowLength * sizeMultiplier), unscale, frameRotation);
            var angle = math.atan2(axisDirection.y, axisDirection.x) + TriangleDefaultFacingOffsetRadians
                                                                     + frameRotation;
            var headSize = PositionArrowHeadSize * sizeMultiplier;
            return new RectTransform2D(tip, layer, angle, TransformDefaults.Size,
                headSize * unscale, defaults.anchor_min, defaults.anchor_max, defaults.pivot);
        }

        public static RectTransform2D BuildCenterHandle(float2 origin, float2 unscale, float layer,
            float sizeMultiplier, float frameRotation = 0f)
        {
            var size = PositionCenterSize * sizeMultiplier;
            return new RectTransform2D(origin, layer, frameRotation, TransformDefaults.Size,
                size * unscale, defaults.anchor_min, defaults.anchor_max, defaults.pivot);
        }

        // ==================== Rotation ====================

        public const float RotationRingRadius = 1.2f;

        public static RectTransform2D BuildRotationRing(float2 origin, float2 unscale, float layer,
            float sizeMultiplier)
        {
            var diameter = RotationRingRadius * 2f * sizeMultiplier;
            return new RectTransform2D(origin, layer, 0f, TransformDefaults.Size,
                diameter * unscale, defaults.anchor_min, defaults.anchor_max, defaults.pivot);
        }

        // ==================== Scale / Size (cube tips instead of triangle heads) ====================

        private const float ScaleArrowLength = 1.2f;
        private const float ScaleShaftThickness = 0.1f;
        public const float ScaleHandleBoxSize = 0.25f;
        public const float ScaleCenterSize = 0.3f;

        public static RectTransform2D BuildScaleShaft(float2 origin, float2 axisDirection, float2 unscale,
            float layer, float sizeMultiplier)
            => BuildShaftTransform(origin, axisDirection, ScaleArrowLength * sizeMultiplier,
                ScaleShaftThickness * sizeMultiplier, unscale, layer, 0f);

        public static RectTransform2D BuildScaleHandleBox(float2 origin, float2 axisDirection, float2 unscale,
            float layer, float sizeMultiplier)
        {
            var tip = origin + Offset(axisDirection * (ScaleArrowLength * sizeMultiplier), unscale, 0f);
            var size = ScaleHandleBoxSize * sizeMultiplier;
            return new RectTransform2D(tip, layer, 0f, TransformDefaults.Size,
                size * unscale, defaults.anchor_min, defaults.anchor_max, defaults.pivot);
        }

        public static RectTransform2D BuildScaleCenterHandle(float2 origin, float2 unscale, float layer,
            float sizeMultiplier)
        {
            var size = ScaleCenterSize * sizeMultiplier;
            return new RectTransform2D(origin, layer, 0f, TransformDefaults.Size,
                size * unscale, defaults.anchor_min, defaults.anchor_max, defaults.pivot);
        }

        /// <summary> A world-sized offset along the piece's frame, carried into the object's local
        /// space: turned by <paramref name="frameRotation"/> first, then unscaled. </summary>
        private static float2 Offset(float2 offset, float2 unscale, float frameRotation)
            => Math2D.RotateVector(offset, frameRotation) * unscale;

        /// <summary> A stretched Square from <paramref name="origin"/> along the frame's +X or +Y
        /// <paramref name="axisDirection"/> - the only two directions any gizmo draws; the length goes
        /// into whichever scale component that axis owns. </summary>
        private static RectTransform2D BuildShaftTransform(float2 origin, float2 axisDirection, float length,
            float thickness, float2 unscale, float layer, float frameRotation)
        {
            var isX = math.abs(axisDirection.x) >= math.abs(axisDirection.y);
            var center = origin + Offset(axisDirection * (length * 0.5f), unscale, frameRotation);
            var scale = isX ? new float2(length, thickness) : new float2(thickness, length);
            return new RectTransform2D(center, layer, frameRotation, TransformDefaults.Size,
                scale * unscale, defaults.anchor_min, defaults.anchor_max, defaults.pivot);
        }
    }
}