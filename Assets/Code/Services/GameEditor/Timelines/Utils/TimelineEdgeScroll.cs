using Unity.Mathematics;

namespace BH.Services.GameEditor.Timelines.Utils
{
    // A BAND, not an edge: engages inside a strip along each edge, ramping from nothing at its inner
    // boundary to full speed at the viewport edge (and beyond). Pixels per second against a real delta time;
    // pure, the caller owns the clock (Docs/Editor/TIMELINES.md, "DRAGGING PAST THE EDGE").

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

        // A band wider than half the viewport would overlap itself, so it is capped at half; on a narrow
        // viewport the speed ramps from the middle outwards, continuous as the panel resizes.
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
