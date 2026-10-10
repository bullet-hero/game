using System.Collections.Generic;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Utils
{
    // The four strips are the object's OWN CHILDREN, so a world-space WEIGHT is divided by the parent's scale
    // per axis (strips are axis-aligned, LineChildrenData.BuildSpan); `size` is not. `center` exists for an
    // effect, outlined by its particles' box. Docs/Editor/EDITOR_VIEWS.md.

    /// <summary> Pure math for the marching-ants border InframeSelectionService draws around a
    /// selected object: the four strips' endpoints, and each one's own thickness/dash step in the
    /// object's local units. </summary>
    public static class SelectionBorderMath
    {
        /// <summary> Strips a border is made of - one per edge, always four of them. </summary>
        public const int StripCount = 4;

        /// <summary> Smallest scale a border is still computed against. An object scaled below it
        /// draws nothing anyway, so the divisor is floored instead of the object being skipped -
        /// a zero would send every local length to infinity. </summary>
        public const float MinScale = 1e-4f;

        // Zooming IN shrinks the world-space dash step (constant PIXELS), so a huge object would be cut into
        // unbounded dashes, each a real inframe object (ResourceSettings.InframeCapacity). The cap trades
        // dash SIZE for COUNT, sized off what can be SEEN (~a hundred dashes across a 4K viewport).

        /// <summary> Dashes one edge is cut into before its step starts stretching instead. </summary>
        public const int MaxDashesPerStrip = 128;

        /// <summary> One edge of the border, in the object's own local units. </summary>
        public readonly struct Strip
        {
            public readonly float2 PointA;
            public readonly float2 PointB;
            public readonly float Thickness;
            public readonly float StepLength;

            // Which colour an edge starts on, for the degenerate rect: opposite edges carry identical
            // patterns, so a zero-height rect overlaps top and bottom into solid blocks. Inverting one of
            // each pair restores the alternation and keeps the mirror (the start points are untouched).

            /// <summary> Whether this edge's dashes start on ColorB rather than ColorA. </summary>
            public readonly bool Inverted;

            public Strip(float2 pointA, float2 pointB, float thickness, float stepLength,
                bool inverted = false)
            {
                PointA = pointA;
                PointB = pointB;
                Thickness = thickness;
                StepLength = stepLength;
                Inverted = inverted;
            }
        }

        /// <summary> A world-space length in the object's local units, per axis: x is what a length
        /// running along X costs, y the same along Y. </summary>
        public static float2 ToLocal(float2 scale, float worldLength)
            => worldLength / math.max(math.abs(scale), MinScale);

        /// <summary> The dash step a strip of <paramref name="length"/> actually gets - the asked
        /// one, or the one that keeps it under <see cref="MaxDashesPerStrip"/> dashes. </summary>
        public static float ClampStep(float length, float step)
            => math.max(step, length / MaxDashesPerStrip);

        /// <summary>
        /// Appends the four strips of the border around an object of <paramref name="size"/> and
        /// <paramref name="scale"/>, given the on-screen thickness/dash step it should end up with
        /// in world units.
        /// </summary>
        public static void CollectStrips(float2 size, float2 scale, float worldThickness, float worldStep,
            List<Strip> buffer, float2 center = default)
        {
            // .x is the weight of a strip whose OWN width runs along X (the left/right ones) and the
            // dash step of a strip whose length runs along X (the top/bottom ones); .y is the mirror.
            var thickness = ToLocal(scale, worldThickness);
            var step = ToLocal(scale, worldStep);

            var half = size * 0.5f;
            // `outer` pushes the horizontal edges one strip thickness past the corner to close it; `mid`
            // offsets each centerline by half its thickness so the border sits OUTSIDE the bounds and covers
            // no content.
            var outer = half + thickness;
            var mid = half + thickness * 0.5f;

            // One strip per corner: the horizontals keep the corners (they overrun), the verticals stop at
            // the object's own half height, so two dash patterns are never stacked in the same four squares.
            var stepX = ClampStep(outer.x * 2f, step.x);
            var stepY = ClampStep(half.y * 2f, step.y);

            // All four run left-to-right and bottom-to-top, never around the perimeter: dashes are cut from a
            // strip's PointA (DashLayout) and a circular walk gives a four-fold symmetry with no mirror. One
            // of each opposite pair is inverted: Strip.Inverted.
            buffer.Add(new Strip(center + new float2(-outer.x, -mid.y), center + new float2(outer.x, -mid.y), thickness.y, stepX)); // bottom
            buffer.Add(new Strip(center + new float2(mid.x, -half.y), center + new float2(mid.x, half.y), thickness.x, stepY)); // right
            buffer.Add(new Strip(center + new float2(-outer.x, mid.y), center + new float2(outer.x, mid.y), thickness.y, stepX, inverted: true)); // top
            buffer.Add(new Strip(center + new float2(-mid.x, -half.y), center + new float2(-mid.x, half.y), thickness.x, stepY, inverted: true)); // left
        }
    }
}
