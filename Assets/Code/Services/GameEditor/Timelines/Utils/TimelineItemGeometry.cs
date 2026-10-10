using Unity.Mathematics;

namespace BH.Services.GameEditor.Timelines.Utils
{
    /// <summary> Pure math for where an item lands ON SCREEN (outside TimelineItemsDrawer, untestable by
    /// construction). A POINT item is one frame wide in the tree but a fixed PIXEL width on screen, CENTERED
    /// on the item's frame-space centre so the marker never drifts off its frame. </summary>
    public static class TimelineItemGeometry
    {
        // A frame is a CELL and a click lands in one: the picked frame is the cell the pointer fell inside,
        // never the nearer boundary (the rule of FrameUtils.ToFrame and TimelineMarqueeMath). Rounding put a
        // click on the playhead one frame left.

        /// <summary> The frame a continuous frame-space position falls in. </summary>
        public static int ToFrameCell(float frame) => (int)math.floor(frame);

        /// <summary> The frame a content-pixel X falls in, for a caller holding pixels. </summary>
        public static int ToFrameCell(float contentX, float frameWidth, int contentOffsetFrames)
            => frameWidth < 1e-3f
                ? contentOffsetFrames
                : ToFrameCell(contentX / frameWidth - contentOffsetFrames);

        /// <summary>
        /// On-screen width of an item. <paramref name="fixedWidthPx"/> above zero pins it there
        /// whatever the zoom; zero (the default for every span item) sizes it in frame space.
        /// </summary>
        public static float ResolveWidthPx(float widthFrames, float frameWidth, float fixedWidthPx)
            => fixedWidthPx > 0f ? fixedWidthPx : widthFrames * frameWidth;

        /// <summary>
        /// Left edge of that box in content-pixel space. <paramref name="startPadFrames"/> is
        /// BaseTimelineView.StartPadFrames - the shift from real frame space into content-local
        /// pixels. A pinned width is centered on the frame-space centre, so the offset is zero for
        /// every item sized in frame space (widthPx == widthFrames * frameWidth).
        /// </summary>
        public static float ResolveLeftPx(float startFrame, float widthFrames, float frameWidth,
            float startPadFrames, float widthPx)
            => (startFrame + startPadFrames) * frameWidth + (widthFrames * frameWidth - widthPx) * 0.5f;

        /// <summary> Half a pinned item's width in FRAMES: how far around the clicked frame a query reaches
        /// so a marker drawn wider than its frame is hit-testable that wide. 0 when nothing is pinned.
        /// </summary>
        public static float ResolveHitToleranceFrames(float fixedWidthPx, float frameWidth)
        {
            if (fixedWidthPx <= 0f || frameWidth < 1e-3f) return 0f;
            return fixedWidthPx * 0.5f / frameWidth;
        }

        // A clip wider than the viewport has its start off screen, so the label slides to the left edge of
        // what is VISIBLE of it (the start while that is on screen). Only the label's translate moves: a
        // scroll costs no layout.

        /// <summary>
        /// How far into a clip its label has to slide to stay on screen, in content pixels.
        /// Zero while the clip's own start is visible. Never past the clip's right edge.
        /// </summary>
        public static float ResolveLabelOffsetPx(float leftPx, float widthPx, float viewportLeftPx)
        {
            var offset = viewportLeftPx - leftPx;
            if (offset <= 0f) return 0f;
            return math.min(offset, math.max(0f, widthPx));
        }

        // A reveal owes a READABLE edge, not a start (Drawers/CLAUDE.md): the SMALLEST scroll that leaves
        // enough of the item, toward the nearer edge; one already showing enough does not move. The margin
        // is in pixels: what must fit is text.

        /// <summary>
        /// The scroll position that reveals <paramref name="minRevealPx"/> of an item, or the whole
        /// of it when it is narrower. False when the viewport already shows that much - the caller
        /// then scrolls nothing.
        /// </summary>
        public static bool TryResolveRevealScrollX(float leftPx, float rightPx, float viewportLeftPx,
            float viewportWidthPx, float minRevealPx, out float scrollX)
        {
            scrollX = viewportLeftPx;
            if (viewportWidthPx <= 0f) return false;

            // Never more than the item has, and never more than the viewport can hold - either would
            // ask for a scroll that cannot satisfy the test that produced it, and the two branches
            // below would then fight each other.
            var need = math.min(minRevealPx, math.max(rightPx - leftPx, 0f));
            need = math.min(need, viewportWidthPx);

            if (rightPx - need < viewportLeftPx)
            {
                scrollX = rightPx - need;
                return true;
            }

            if (leftPx + need > viewportLeftPx + viewportWidthPx)
            {
                scrollX = leftPx + need - viewportWidthPx;
                return true;
            }

            return false;
        }

        /// <summary> Does a content-pixel X fall inside a box, and how far is it from its centre. </summary>
        public static bool TryGetDistanceToCenter(float x, float leftPx, float widthPx, out float distance)
        {
            distance = math.abs(x - (leftPx + widthPx * 0.5f));
            return x >= leftPx && x <= leftPx + widthPx;
        }
    }
}
