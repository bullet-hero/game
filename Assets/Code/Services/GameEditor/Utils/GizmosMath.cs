using BH.Shared;
using BH.Shared.Transforms;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Utils
{
    /// <summary>
    /// Pure math for converting a world-space drag delta into whichever local space a gizmo track
    /// actually stores (anchored local position, normalized anchor, normalized pivot), plus the
    /// snap-to-grid helpers used when GizmosModeService.SnapEnabled is on. Every conversion here is
    /// the inverse of the matching forward composition in RectTransform2D.Apply/GetAlignmentPoint -
    /// read those first if the math here looks unfamiliar.
    /// </summary>
    public static class GizmosMath
    {
        /// <summary> World-space delta -> the object's own anchored-position delta (Positions
        /// track). Inverse of RectTransform2D.Apply's `selfOffset = (position * parent.scale)
        /// .RotateVectorFast(...)` step - unrotate by the PARENT's rotation, unscale by the
        /// PARENT's scale, since Position is defined in the parent's rotated/scaled space. </summary>
        public static float2 WorldDeltaToLocal(RectTransform2D parent, float2 worldDelta)
        {
            var unrotated = worldDelta.RotateVector(-parent.rotation);
            return unrotated / parent.scale;
        }

        /// <summary> World-space delta -> normalized [0,1] AnchorMin/AnchorMax delta. Inverse of
        /// Apply's `anchorLocal = lerp(-parentHalfFullSize, parentHalfFullSize, anchorNormalized)
        /// .RotateVectorFast(...)` step - unrotate by the parent's rotation, then divide by the
        /// parent's FullSize (== 2 * HalfFullSize, the lerp's full span). </summary>
        public static float2 WorldDeltaToAnchorDelta(RectTransform2D parent, float2 worldDelta)
        {
            var unrotated = worldDelta.RotateVector(-parent.rotation);
            return unrotated / parent.FullSize;
        }

        /// <summary> World-space delta -> normalized [0,1] Pivot delta. Inverse of
        /// GetAlignmentPoint/GetCenterPoint's `pivotPoint = lerp(-halfFullSize, halfFullSize, pivot)
        /// .RotateVectorFast(...)` step - unlike anchors this uses the OBJECT'S OWN rotation/size,
        /// not its parent's, since pivot is defined within the object's own rotated box.
        /// NOTE: sign/direction (does the handle track the cursor 1:1, or does the box appear to
        /// move opposite the drag since GetCenterPoint = position - pivotPoint) needs confirming
        /// against Unity's own pivot-handle feel in the Editor - flip the sign here if it feels
        /// inverted in play. </summary>
        public static float2 WorldDeltaToPivotDelta(RectTransform2D self, float2 worldDelta)
        {
            var unrotated = worldDelta.RotateVector(-self.rotation);
            return unrotated / self.FullSize;
        }

        public static float2 SnapFloat2(float2 value, float step)
        {
            if (step <= 0f) return value;
            return math.round(value / step) * step;
        }
        public static float SnapFloat(float value, float step)
        {
            if (step <= 0f) return value;
            return math.round(value / step) * step;
        }
        public static float SnapAngleRadians(float radians, float stepRadians)
        {
            if (stepRadians <= 0f) return radians;
            return math.round(radians / stepRadians) * stepRadians;
        }
    }
}
