using Unity.Mathematics;

namespace BH.Services.GameEditor.Timelines.Utils
{
    // DRAGGING SOMETHING PAST THE EDGE OF THE VIEW HAS TO MOVE THE VIEW, which is the affordance
    // every timeline in every editor has and this one did not: a clip could only be dragged as far
    // as the viewport showed, so moving one across a long level meant dropping it, panning, picking
    // it up again, and doing that as many times as the level was wide.
    //
    // A BAND, NOT AN EDGE. The pointer does not have to leave the viewport for this to engage - it
    // starts as soon as it enters a strip along the inside of each edge, and ramps from nothing at
    // the strip's inner boundary to full speed at the viewport's own edge. A hard edge would give
    // the author one pixel to aim at and no control at all over the speed, and a pointer dragged
    // OUTSIDE the viewport (which is legal while it is captured) simply stays at full speed rather
    // than accelerating without bound.
    //
    // PIXELS PER SECOND, resolved per tick against a real delta time, so the scroll travels the same
    // distance on a phone at 30 fps and a desktop at 240. The caller owns the clock; this is pure.
    //
    // Pure and therefore testable, which is the same split TimelineMarqueeMath and TimelineDragMath
    // make: what a gesture COMPUTES is separable from the pointer events that drive it, and UI
    // Toolkit dispatches no event a test can construct.

    /// <summary> How fast a viewport scrolls while something is dragged near its edge. </summary>
    public static class TimelineEdgeScroll
    {
        /// <summary> Pixels per second, per axis, positive meaning "scroll towards the far end".
        /// Zero on an axis whose edge the pointer is nowhere near. </summary>
        public static float2 ResolveVelocity(float2 pointer, float2 viewportSize, float bandPx,
            float speedPxPerSecond)
        {
            if (bandPx <= 0f || speedPxPerSecond <= 0f) return float2.zero;
            if (viewportSize.x <= 0f || viewportSize.y <= 0f) return float2.zero;

            return new float2(
                ResolveAxis(pointer.x, viewportSize.x, bandPx, speedPxPerSecond),
                ResolveAxis(pointer.y, viewportSize.y, bandPx, speedPxPerSecond));
        }

        // A BAND WIDER THAN HALF THE VIEWPORT WOULD OVERLAP ITSELF and the two ends would fight, so
        // it is capped at half - on a viewport narrower than two bands the whole of it is live and
        // the speed still ramps from the middle outwards, which is the only reading that stays
        // continuous as the panel is resized.
        private static float ResolveAxis(float position, float size, float bandPx, float speed)
        {
            var band = math.min(bandPx, size * 0.5f);
            if (band <= 0f) return 0f;

            if (position < band) return -Ramp(band - position, band) * speed;

            var fromEnd = size - position;
            if (fromEnd < band) return Ramp(band - fromEnd, band) * speed;

            return 0f;
        }

        /// <summary> Nothing at the band's inner boundary, full at the viewport's edge and beyond. </summary>
        private static float Ramp(float depth, float band) => math.saturate(depth / band);
    }
}
