using BH.Shared;
using BH.SDK.Transforms;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Utils
{
    // Every conversion is the inverse of the matching forward step in RectTransform2D.Apply/
    // GetAlignmentPoint, and every division is SIGNED: a mirrored (negative) parent is undone by
    // dividing by its negative extent. Only a zero extent is special - it maps to no change.

    /// <summary> Pure math turning a world-space drag delta into the local space a gizmo track stores
    /// (anchored position, normalized anchor, normalized pivot), placing the handles, and the snap
    /// helpers used while GizmosModeService.SnapEnabled is on. </summary>
    public static class GizmosMath
    {
        /// <summary> Below this an extent is treated as zero: nothing it scales can move. </summary>
        public const float MinExtent = 1e-6f;

        /// <summary> World-space delta -> the object's own anchored-position delta (Positions
        /// track): unrotate by the PARENT's rotation, unscale by the PARENT's scale. </summary>
        public static float2 WorldDeltaToLocal(RectTransform2D parent, float2 worldDelta)
        {
            var unrotated = worldDelta.RotateVector(-parent.rotation);
            return SafeDivide(unrotated, parent.scale);
        }

        /// <summary> World-space delta -> normalized AnchorMin/AnchorMax delta: unrotate by the
        /// parent's rotation, divide by the parent's FullSize (the span Apply lerps the anchor over). </summary>
        public static float2 WorldDeltaToAnchorDelta(RectTransform2D parent, float2 worldDelta)
        {
            var unrotated = worldDelta.RotateVector(-parent.rotation);
            return SafeDivide(unrotated, parent.FullSize);
        }

        /// <summary> World-space delta -> normalized Pivot delta. Unlike anchors this uses the
        /// OBJECT'S OWN rotation and FullSize, since a pivot lives inside the object's own box. </summary>
        public static float2 WorldDeltaToPivotDelta(RectTransform2D self, float2 worldDelta)
        {
            var unrotated = worldDelta.RotateVector(-self.rotation);
            return SafeDivide(unrotated, self.FullSize);
        }

        /// <summary> <paramref name="value"/> / <paramref name="divisor"/> per component, signed; a
        /// component whose divisor is within <see cref="MinExtent"/> of zero answers zero. </summary>
        public static float2 SafeDivide(float2 value, float2 divisor)
            => math.select(value / divisor, float2.zero, math.abs(divisor) < MinExtent);

        /// <summary> The per-axis factor that cancels a parent's <paramref name="scale"/> in a
        /// child: 1/scale with the sign kept and the magnitude floored at
        /// <see cref="SelectionBorderMath.MinScale"/>, so it is always finite. </summary>
        public static float2 InverseScale(float2 scale)
        {
            var sign = math.select(new float2(1f), new float2(-1f), scale < 0f);
            return sign / math.max(math.abs(scale), SelectionBorderMath.MinScale);
        }

        /// <summary> Where an anchor handle sits in the selected object's local space: the point
        /// <paramref name="anchor"/> names on the PARENT's rect (plus a world-space
        /// <paramref name="worldNudge"/>), carried into the space of a child of <paramref name="self"/>. </summary>
        public static float2 AnchorHandleLocal(RectTransform2D self, RectTransform2D parent, float2 anchor,
            float2 worldNudge = default)
        {
            var world = parent.GetAlignmentPoint(anchor) + worldNudge;
            var unrotated = (world - self.GetCenterPoint()).RotateVector(-self.rotation);
            return unrotated * InverseScale(self.scale);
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