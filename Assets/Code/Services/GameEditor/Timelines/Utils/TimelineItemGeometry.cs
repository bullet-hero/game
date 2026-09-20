using Unity.Mathematics;

namespace BH.Services.GameEditor.Timelines.Utils
{
    /// <summary>
    /// Pure math for where a timeline item lands ON SCREEN: the frame-space geometry the segment
    /// tree indexes is not always the pixel geometry the item is drawn (and clicked) at. Kept out
    /// of TimelineItemsDrawer for the same reason as TimelineDragMath - a pointer event cannot be
    /// constructed in EditMode, so anything inside the drawer is untestable by construction.
    ///
    /// A POINT item (a keyframe marker, LocalTimelineView/EventsTimelineView) is one frame wide in
    /// the tree, which is what keeps queries, snapping and drag deltas in frames - but one frame is
    /// a zoom-dependent number of pixels, so the marker used to shrink to nothing on zoom-out and
    /// stretch on zoom-in. A fixed pixel width decouples the two: the tree keeps the frame, the
    /// screen keeps the size, and the box stays CENTERED on the item's frame-space centre so the
    /// marker never drifts off the frame it stands for.
    /// </summary>
    public static class TimelineItemGeometry
    {
        // A FRAME IS A CELL AND A CLICK LANDS IN ONE, so the frame a pointer picked is the cell it
        // fell inside - never the nearer cell boundary. ResolveLeftPx draws frame F at
        // (F + contentOffsetFrames) * frameWidth and everything that labels a frame follows it: the
        // playhead bar spans that cell, the ruler number sits over its middle, a point marker is
        // centred on it. Rounding a pointer instead answers with the cell whose EDGE is nearest, so
        // the pre-image of F is half a cell left of the cell F is drawn in - which is why clicking
        // the playhead line, or anywhere in the half cell right of a frame's own number, created the
        // keyframe one frame to the left. This is the same rule FrameUtils.ToFrame states for time,
        // and TimelineMarqueeMath already floored: those three are one rule, not three.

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

        /// <summary>
        /// Half of a pinned item's width, in FRAMES - how far around the clicked frame a query has
        /// to reach so that a marker drawn wider than its frame is also hit-testable that wide.
        /// Zero when nothing is pinned, which leaves the old zero-width point query untouched.
        /// </summary>
        public static float ResolveHitToleranceFrames(float fixedWidthPx, float frameWidth)
        {
            if (fixedWidthPx <= 0f || frameWidth < 1e-3f) return 0f;
            return fixedWidthPx * 0.5f / frameWidth;
        }

        // A clip wider than the viewport has its own start off screen, and the label anchored
        // there goes with it - so a long object reads as an unnamed bar for as long as it is the
        // thing being looked at. The label therefore slides along inside the clip to stay at the
        // left edge of what is actually VISIBLE of it: the start of the object while the start is
        // on screen (the anchor, and the resting state of every clip that fits), the viewport's own
        // left edge while it is not. Nothing about the clip itself moves - only where its name is
        // drawn inside it - and the offset is a translate on the label, never a width or a padding,
        // so a scroll costs no layout pass on any of the clips it slides.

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

        // WHAT A REVEAL OWES THE AUTHOR IS A READABLE EDGE, NOT A START. Bringing an item "fully
        // into view" answers a clip longer than the viewport by jumping to its first frame, which
        // throws away the part of the timeline the author was looking at to show them the one part
        // they were not - and they had already found the object, or they could not have selected it.
        // What was actually missing is the NAME: the label slides to the left edge of whatever is
        // visible (ResolveLabelOffsetPx), so a clip showing five pixels of itself shows five pixels
        // of its name.
        //
        // So the question is not "is it inside" but "is enough of it inside", and the answer is the
        // SMALLEST scroll that makes it so - toward whichever edge is nearer, which for a clip
        // hanging off the left is its right end and for one hanging off the right is its start. A
        // clip already showing enough of itself does not move at all, which is what keeps stepping
        // through neighbours from dragging the timeline around.
        //
        // The margin is in PIXELS rather than frames on purpose: what has to fit is text, and a
        // frame is worth a different number of pixels at every zoom.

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
