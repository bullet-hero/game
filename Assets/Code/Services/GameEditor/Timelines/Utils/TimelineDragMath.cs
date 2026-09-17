using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Services.GameEditor.Models;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Timelines.Utils
{
    /// <summary>
    /// Pure math behind the Edges gesture: which part of a clip the pointer grabbed, and what a
    /// resize by N frames does to a span. Kept out of TimelineItemsDrawer for the usual reason -
    /// a PointerDownEvent cannot be constructed in EditMode, so anything inside the drawer is
    /// untestable by construction (same split as ViewportPointerRoles).
    /// </summary>
    public static class TimelineDragMath
    {
        /// <summary> Share of a clip's width the two edge zones may never eat between them, so a
        /// short clip always keeps a middle to slip by. </summary>
        private const float MaxEdgeShare = 0.4f;

        /// <summary>
        /// Which zone <paramref name="localX"/> (pixels from the clip's own left edge) falls into.
        /// On a clip narrower than two handles the zones would meet and the body would be
        /// unreachable, so the handle shrinks with the clip instead.
        /// </summary>
        public static TimelineItemEdge ResolveEdge(float localX, float widthPx, float edgeHandlePx)
        {
            if (widthPx <= 0f) return TimelineItemEdge.None;

            var handle = math.min(edgeHandlePx, widthPx * MaxEdgeShare);
            if (handle <= 0f) return TimelineItemEdge.None;

            if (localX <= handle) return TimelineItemEdge.Start;
            if (localX >= widthPx - handle) return TimelineItemEdge.End;
            return TimelineItemEdge.None;
        }

        /// <summary> Pixel drag distance to whole frames at the current zoom. </summary>
        public static int PixelsToFrames(float deltaPx, float frameWidth)
        {
            if (frameWidth <= 0f) return 0;
            return (int)math.round(deltaPx / frameWidth);
        }

        /// <summary>
        /// Applies an edge drag to a span. The span is returned as AUTHORED - never fitted into a
        /// parent (see Core's FrameSpanFitMath header); only the format's own floors are enforced,
        /// so a start can't go below frame 0 and a duration can't drop under one frame.
        /// </summary>
        public static FrameSpan ResizeSpan(FrameSpan span, TimelineItemEdge edge, int deltaFrame)
        {
            switch (edge)
            {
                case TimelineItemEdge.Start:
                {
                    // FromBounds, not WithStart: the latter keeps the duration and MOVES the span,
                    // which is the drag Selection already performs. Trimming holds the far edge
                    // still and changes the length.
                    var start = math.max(FrameRules.MinFrame, span.StartFrame + deltaFrame);
                    var maxStart = span.EndFrame - FrameRules.MinFrameDuration;
                    return FrameSpan.FromBounds(math.min(start, maxStart), span.EndFrame, span.Anchors);
                }
                case TimelineItemEdge.End:
                {
                    var end = math.max(span.StartFrame + FrameRules.MinFrameDuration, span.EndFrame + deltaFrame);
                    return span.WithEnd(end);
                }
                default:
                    return span;
            }
        }

        /// <summary>
        /// How far a span's content may slip before a keyframe would leave it. Keyframe frames are
        /// local to the span, so the room left is decided by the earliest and the latest one - a
        /// track with no keyframes at all constrains nothing (an empty collection is valid data,
        /// not missing data).
        /// </summary>
        public static int ClampSlip(int deltaFrame, int minLocalFrame, int maxLocalFrame, int frameDuration)
        {
            if (minLocalFrame > maxLocalFrame) return deltaFrame; // nothing keyframed, nothing to hold back

            var lowest = FrameRules.MinFrame - minLocalFrame;
            var highest = FrameRules.LastFrameOf(frameDuration) - maxLocalFrame;
            // A span shortened below what it already holds leaves no legal slip at all - refuse the
            // whole gesture rather than cropping keyframes the author never asked to lose.
            if (highest < lowest) return 0;

            return math.clamp(deltaFrame, lowest, highest);
        }
    }
}
