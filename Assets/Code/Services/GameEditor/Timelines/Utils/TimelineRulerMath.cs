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
        /// Visible frame range snapped to the step grid.
        /// Returns false on degenerate scale (nothing to draw).
        /// </summary>
        public static bool TryGetVisibleRange(in TimelineDrawContext context, float pixelsPerFrame,
            float minSpacingPx, float overscanPx,
            out int firstFrame, out int lastFrame, out int step, out float frameWidth)
        {
            firstFrame = 0;
            lastFrame = -1;
            step = 1;

            frameWidth = pixelsPerFrame * context.Scale;
            if (frameWidth < 1e-3f) return false;

            // adaptive step: minimum number of frames between marks -> nearest "nice" step
            step = SelectStep(minSpacingPx / frameWidth);

            firstFrame = (int)math.floor((context.ViewportPosition.x - overscanPx) / frameWidth);
            lastFrame = (int)math.ceil((context.ViewportMax.x + overscanPx) / frameWidth);
            var maxFrame = (int)math.round(context.ContentSize.x / frameWidth);

            firstFrame = math.max(firstFrame, 0);
            firstFrame -= firstFrame % step; // snap to the step grid so marks don't "jump" when scrolling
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