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

        /// <summary> Does a content-pixel X fall inside a box, and how far is it from its centre. </summary>
        public static bool TryGetDistanceToCenter(float x, float leftPx, float widthPx, out float distance)
        {
            distance = math.abs(x - (leftPx + widthPx * 0.5f));
            return x >= leftPx && x <= leftPx + widthPx;
        }
    }
}
