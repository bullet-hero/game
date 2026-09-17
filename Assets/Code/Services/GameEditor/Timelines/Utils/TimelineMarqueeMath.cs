using BH.Shared.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Services.GameEditor.Timelines.Utils
{
    /// <summary>
    /// Pure math behind the Marquee tool: the box a drag drew, quantized onto the frame/lane grid,
    /// plus the three things the rest of the editor asks of it - where to draw it, what to query
    /// the segment tree with, and (on the Events timeline) which of two selections owns the catch.
    /// Kept out of BaseTimelineView for the same reason as TimelineDragMath: a pointer event cannot
    /// be constructed in EditMode, so anything inside a view is untestable by construction.
    /// </summary>
    public static class TimelineMarqueeMath
    {
        // A FRAME IS A CELL AND THE TREE ANSWERS A CLOSED INTERVAL, which is the one place these two
        // conventions have to be reconciled. Cell F occupies [F, F+1) in the tree's own frame space,
        // so the box over cells [FrameMin, FrameMax] is the half-open range [FrameMin, FrameMax+1) -
        // but TimelineSegmentTree.Query keeps an item whose EndX merely TOUCHES xMin and drops one
        // whose StartX merely exceeds xMax. Shrinking the query by a fraction of a frame at both
        // ends turns the closed interval back into the half-open one: a clip ending exactly where
        // the box begins is not in it, and a point drawn half inside the last cell still is.

        /// <summary> Fraction of a frame the tree query is pulled in by at both ends. </summary>
        private const float QueryEpsilonFrames = 1e-3f;

        /// <summary>
        /// A marquee box in WHOLE frames and WHOLE lanes. Both bounds are INCLUSIVE, i.e. this is
        /// the set of grid cells the box covers rather than a pixel rectangle - which is what makes
        /// the drawn box land on the grid by construction and survive a zoom mid-drag.
        /// </summary>
        public readonly struct MarqueeRect
        {
            public readonly int FrameMin;
            public readonly int FrameMax;
            public readonly int LaneMin;
            public readonly int LaneMax;

            public MarqueeRect(int frameMin, int frameMax, int laneMin, int laneMax)
            {
                FrameMin = frameMin;
                FrameMax = frameMax;
                LaneMin = laneMin;
                LaneMax = laneMax;
            }

            /// <summary> How many frame cells the box covers - never zero for a resolved box. </summary>
            public int FrameCount => FrameMax - FrameMin + 1;

            /// <summary> How many lanes the box covers - never zero for a resolved box. </summary>
            public int LaneCount => LaneMax - LaneMin + 1;
        }

        /// <summary> Which selection a mixed catch on the Events timeline belongs to. </summary>
        public enum MarqueeTarget : byte
        {
            None = 0,
            Keys = 1,
            Beats = 2,
        }

        /// <summary>
        /// The grid cells a drag from <paramref name="startContent"/> to <paramref name="endContent"/>
        /// (both content pixels, Main area) covers, clamped to what the timeline actually holds.
        /// False when the box lies entirely outside it - there is nothing to draw and nothing to
        /// query. <paramref name="maxLane"/> is BaseTimelineView.MaxLane, i.e. EXCLUSIVE.
        /// </summary>
        public static bool TryResolve(float2 startContent, float2 endContent,
            float frameWidth, float laneHeight, int contentOffsetFrames,
            int minLane, int maxLane, int firstFrame, int lastFrame, out MarqueeRect rect)
        {
            rect = default;
            if (frameWidth < 1e-3f || laneHeight < 1e-3f) return false;

            // THE SAME CONVERSION TimelineItemsDrawer.TryContentToFrameLane MAKES, and that is an
            // obligation rather than a coincidence: a box has to catch what a click on the same
            // pixel catches. Floor on BOTH ends (not floor/ceil-1) so the box is symmetric under
            // swapping the two corners and a zero-length drag covers exactly one cell.
            //
            // math.floor rather than an (int) cast is load-bearing on the lane axis: a lane IS an
            // effective Layer, which goes negative (ValueRules.MinLayer), and (int)(-0.3f) is 0.
            var frameA = (int)math.floor(startContent.x / frameWidth) - contentOffsetFrames;
            var frameB = (int)math.floor(endContent.x / frameWidth) - contentOffsetFrames;
            var laneA = (int)math.floor(startContent.y / laneHeight) + minLane;
            var laneB = (int)math.floor(endContent.y / laneHeight) + minLane;

            var frameMin = math.max(math.min(frameA, frameB), firstFrame);
            var frameMax = math.min(math.max(frameA, frameB), lastFrame);
            var laneMin = math.max(math.min(laneA, laneB), minLane);
            var laneMax = math.min(math.max(laneA, laneB), maxLane - 1);

            if (frameMax < frameMin || laneMax < laneMin) return false;

            rect = new MarqueeRect(frameMin, frameMax, laneMin, laneMax);
            return true;
        }

        /// <summary>
        /// Where that box is drawn, in content pixels. The exact inverse of
        /// <see cref="TryResolve"/>, which is what makes the drawn edges sit on whole frames and
        /// whole lanes by construction instead of by a rounding pass.
        /// </summary>
        public static Rect ToContentRect(in MarqueeRect rect, float frameWidth, float laneHeight,
            int contentOffsetFrames, int minLane)
            => new(
                (rect.FrameMin + contentOffsetFrames) * frameWidth,
                (rect.LaneMin - minLane) * laneHeight,
                rect.FrameCount * frameWidth,
                rect.LaneCount * laneHeight);

        /// <summary>
        /// The box as a segment-tree query. Requirement "a clip is caught when it TOUCHES the box"
        /// needs no filtering on top of this - TimelineSegmentTree.Query already answers by
        /// intersection.
        /// </summary>
        public static TimelineViewport ToQueryViewport(in MarqueeRect rect)
        {
            // Width is measured to FrameMax + 1 (the trailing edge of the last cell), not to
            // FrameMax: a point item is stored half a frame wide either side of its own frame, so
            // querying to the cell's leading edge would miss the half of it drawn inside the box.
            var startX = rect.FrameMin + QueryEpsilonFrames;
            var endX = rect.FrameMax + 1f - QueryEpsilonFrames;
            return new TimelineViewport(startX, rect.LaneMin, endX - startX, rect.LaneCount);
        }

        /// <summary>
        /// Which selection a box catching both kinds of Events item belongs to. The inspector shows
        /// one of the two, so a mixed catch has to pick: keys win, because 25 key lanes against one
        /// beat lane means a wide box almost certainly grazed the beat lane by accident.
        /// </summary>
        public static MarqueeTarget ResolveMixedTarget(bool anyKeys, bool anyBeats)
        {
            if (anyKeys) return MarqueeTarget.Keys;
            return anyBeats ? MarqueeTarget.Beats : MarqueeTarget.None;
        }
    }
}
