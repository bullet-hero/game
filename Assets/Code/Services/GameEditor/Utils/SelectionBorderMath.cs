using System.Collections.Generic;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Utils
{
    // The four strips are the object's OWN CHILDREN, so everything here is expressed in the parent's
    // local units and RectTransform2D.Apply multiplies it by the parent's scale on its way to the
    // screen. That is the whole reason a world-space weight has to be DIVIDED by that scale here:
    // the same authored number then reaches the screen at the same width no matter how the selected
    // object is scaled. Per axis, not uniformly - a non-uniform scale stretches the two axes by
    // different factors, and both strips are axis-aligned (rotation 0, see LineChildrenData
    // .BuildSpan's own header for why they must stay that way).
    //
    // Only the WEIGHT is divided out. `size` is not: the border exists to describe the object's
    // rect, so its endpoints stay exactly that rect's bounds.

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

        // Zooming IN shrinks the world-space dash step (that is the point - it is a constant number
        // of PIXELS), so an object far larger than the viewport would otherwise be cut into a dash
        // per screen-width-worth of it, unboundedly: at the minimum zoom the same border costs tens
        // of times the dashes it does at the default one, and every one of them is a real inframe
        // object out of ResourceSettings.InframeCapacity. The cap trades dash SIZE for dash COUNT -
        // the far end of the strip is off screen anyway, so a stretched dash there is invisible,
        // while the alternative is the whole editor's inframe reserve going to one selection.
        //
        // Sized off what can be SEEN, not off the reserve: a strip spanning the full width of a
        // 4K viewport at the authored step is on the order of a hundred dashes, so anything at or
        // above that is never reached by a border the author is actually looking at.

        /// <summary> Dashes one edge is cut into before its step starts stretching instead. </summary>
        public const int MaxDashesPerStrip = 128;

        /// <summary> One edge of the border, in the object's own local units. </summary>
        public readonly struct Strip
        {
            public readonly float2 PointA;
            public readonly float2 PointB;
            public readonly float Thickness;
            public readonly float StepLength;

            public Strip(float2 pointA, float2 pointB, float thickness, float stepLength)
            {
                PointA = pointA;
                PointB = pointB;
                Thickness = thickness;
                StepLength = stepLength;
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
            List<Strip> buffer)
        {
            // .x is the weight of a strip whose OWN width runs along X (the left/right ones) and the
            // dash step of a strip whose length runs along X (the top/bottom ones); .y is the mirror.
            var thickness = ToLocal(scale, worldThickness);
            var step = ToLocal(scale, worldStep);

            var half = size * 0.5f;
            // `outer` pushes each edge's own endpoints a full perpendicular-strip thickness past the
            // object's actual corner (along the edge's own direction), so the 4 separate strips
            // overlap at the corners instead of leaving square notches. `mid` offsets each edge's
            // centerline (perpendicular to its own direction) by half its own thickness, so the
            // whole border sits OUTSIDE the object's bounds instead of straddling it and covering
            // its content.
            var outer = half + thickness;
            var mid = half + thickness * 0.5f;

            // Every strip runs the full `outer` span of its own axis, so one clamp per axis covers
            // the pair that shares it.
            var stepX = ClampStep(outer.x * 2f, step.x);
            var stepY = ClampStep(outer.y * 2f, step.y);

            buffer.Add(new Strip(new float2(-outer.x, -mid.y), new float2(outer.x, -mid.y), thickness.y, stepX)); // bottom
            buffer.Add(new Strip(new float2(mid.x, -outer.y), new float2(mid.x, outer.y), thickness.x, stepY)); // right
            buffer.Add(new Strip(new float2(outer.x, mid.y), new float2(-outer.x, mid.y), thickness.y, stepX)); // top
            buffer.Add(new Strip(new float2(-mid.x, outer.y), new float2(-mid.x, -outer.y), thickness.x, stepY)); // left
        }
    }
}
