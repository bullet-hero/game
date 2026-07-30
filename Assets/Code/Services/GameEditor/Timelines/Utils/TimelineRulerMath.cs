using Unity.Mathematics;

namespace BH.Services.GameEditor.Timelines.Utils
{
    /// <summary>
    /// Shared math for the frame ruler. Extracted separately so that FrameTextDrawer (labels)
    /// and FrameLinesDrawer (grid lines) calculate step and range with the SAME code —
    /// then lines are guaranteed to match labels at any zoom, rather than "almost match"
    /// due to two independent implementations.
    /// </summary>
    public static class TimelineRulerMath
    {
        /// <summary>
        /// Visible frame range snapped to the step grid, in REAL frame space - always anchored to
        /// real frame 0 regardless of zoom/scroll, even though the underlying content-local pixel
        /// space is shifted right by startPadFrames (BaseTimelineView.StartPadFrames). Snapping
        /// happens here, in real-frame terms, BEFORE any caller adds startPadFrames back for
        /// rendering position - snapping in content-local (post-pad) space instead would make the
        /// grid/labels land on "nice" LOCAL numbers but odd real ones (e.g. 4, 9, 14... instead of
        /// 0, 5, 10... whenever startPadFrames doesn't evenly divide step). The negative range down
        /// to -startPadFrames is intentionally reachable - that's the padding's whole purpose - but
        /// it exists purely as this internal rendering trick, real frame 0 is what actually matters.
        /// Returns false on degenerate scale (nothing to draw).
        /// </summary>
        public static bool TryGetVisibleRange(in TimelineDrawContext context, float pixelsPerFrame,
            float minSpacingPx, float overscanPx, int startPadFrames,
            out int firstFrame, out int lastFrame, out int step, out float frameWidth)
        {
            firstFrame = 0;
            lastFrame = -1;
            step = 1;

            frameWidth = pixelsPerFrame * context.Scale;
            if (frameWidth < 1e-3f) return false;

            // adaptive step: minimum number of frames between marks -> nearest "nice" step
            step = SelectStep(minSpacingPx / frameWidth);

            // Convert content-local pixel viewport into REAL frame space by subtracting the pad.
            firstFrame = (int)math.floor((context.ViewportPosition.x - overscanPx) / frameWidth) - startPadFrames;
            lastFrame = (int)math.ceil((context.ViewportMax.x + overscanPx) / frameWidth) - startPadFrames;
            var maxFrame = (int)math.round(context.ContentSize.x / frameWidth) - startPadFrames;

            firstFrame = math.max(firstFrame, -startPadFrames); // never draw further left than the padded region allows
            // Floor-snap to the step grid so marks don't "jump" when scrolling - a plain `%` is not
            // enough here since firstFrame can now be negative (inside the pad) and C#'s `%` keeps
            // the dividend's sign, which would snap AWAY from (not towards) real frame 0.
            var mod = firstFrame % step;
            if (mod < 0) mod += step;
            firstFrame -= mod;
            lastFrame = math.min(lastFrame, maxFrame);

            return lastFrame >= firstFrame;
        }

        /// <summary> "Nice" steps: 1, 2, 5, 10, 20, 50, 100, 200, 500 ... </summary>
        public static int SelectStep(float minFrames)
        {
            var pow = 1;
            while (pow < int.MaxValue / 10)
            {
                if (pow >= minFrames) return pow;
                if (pow * 2 >= minFrames) return pow * 2;
                if (pow * 5 >= minFrames) return pow * 5;
                pow *= 10;
            }
            return pow;
        }
    }
}