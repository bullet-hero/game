using BH.Shared.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Services.GameEditor.Timelines.Utils
{
    /// <summary> Pure math behind the Marquee tool: the dragged box quantized onto the frame/lane grid,
    /// where to draw it, how to query the tree, and (Events) which of two selections owns the catch. Outside
    /// BaseTimelineView because a pointer event cannot be built in EditMode. </summary>
    public static class TimelineMarqueeMath
    {
        // A frame is a CELL, the tree answers a CLOSED interval: cells [FrameMin, FrameMax] are half-open up
        // to FrameMax+1, but Query keeps an item whose EndX merely TOUCHES xMin. Shrinking the query by a
        // fraction of a frame at both ends restores half-open: a clip ending where the box begins is out.

        /// <summary> Fraction of a frame the tree query is pulled in by at both ends. </summary>
        private const float QueryEpsilonFrames = 1e-3f;

        /// <summary> A marquee box in WHOLE frames and lanes, both bounds INCLUSIVE: the grid cells covered,
        /// not a pixel rectangle, so the drawn box lands on the grid and survives a zoom mid-drag.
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

            // Must equal TimelineItemsDrawer.TryContentToFrameLane (a box catches what a click on that pixel
            // catches). Floor on BOTH ends: swapping corners is symmetric and a zero-length drag covers one
            // cell. math.floor, not an (int) cast: a lane is an effective Layer and goes negative.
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

        /// <summary> Where the box is drawn, in content pixels: the exact inverse of <see
        /// cref="TryResolve"/>, so edges sit on whole frames and lanes by construction. </summary>
        public static Rect ToContentRect(in MarqueeRect rect, float frameWidth, float laneHeight,
            int contentOffsetFrames, int minLane)
            => new(
                (rect.FrameMin + contentOffsetFrames) * frameWidth,
                (rect.LaneMin - minLane) * laneHeight,
                rect.FrameCount * frameWidth,
                rect.LaneCount * laneHeight);

        /// <summary> The box as a segment-tree query; Query already answers by intersection, so "caught when
        /// it TOUCHES" needs no filter. </summary>
        public static TimelineViewport ToQueryViewport(in MarqueeRect rect)
        {
            // Width is measured to FrameMax + 1 (the trailing edge of the last cell), not to
            // FrameMax: a point item is stored half a frame wide either side of its own frame, so
            // querying to the cell's leading edge would miss the half of it drawn inside the box.
            var startX = rect.FrameMin + QueryEpsilonFrames;
            var endX = rect.FrameMax + 1f - QueryEpsilonFrames;
            return new TimelineViewport(startX, rect.LaneMin, endX - startX, rect.LaneCount);
        }

        /// <summary> Which selection a mixed Events catch belongs to: keys win, as many key lanes against
        /// one beat lane means the beat lane was grazed by accident. </summary>
        public static MarqueeTarget ResolveMixedTarget(bool anyKeys, bool anyBeats)
        {
            if (anyKeys) return MarqueeTarget.Keys;
            return anyBeats ? MarqueeTarget.Beats : MarqueeTarget.None;
        }
    }
}
