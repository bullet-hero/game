using System.Collections.Generic;
using BH.SDK.Models.Events;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;

namespace BH.GameEditor.Utils
{
    // A beat segment is addressed by its own StartFrame rather than by a list index or an id of its
    // own, and that is the same identity every level-global keyframe already uses (KeyId is track +
    // frame). It works for exactly one reason: segments may not overlap, so no two of them can start
    // on the same frame. The cost is the one the keyframe tracks already pay - an edit that moves a
    // segment changes its identity, so whoever held it re-selects at the new start (the same
    // reselect-after-move dance EventsTimelineView does for keyframes).
    //
    // The list is kept sorted by start on insert. Nothing in the format demands it - the analyzer
    // does not assume an order - but a sorted list makes "the segment before this frame" and the
    // whole timeline's drawing order free rather than a sort per redraw.

    /// <summary> Lookup/insert helpers over a level's <see cref="BeatSegment"/> list. </summary>
    public static class BeatSegmentUtils
    {
        /// <summary> Index of the segment starting exactly on this frame, or -1. </summary>
        public static int FindIndexByStart(List<BeatSegment> segments, int startFrame)
        {
            if (segments == null) return -1;

            for (var i = 0; i < segments.Count; i++)
            {
                var segment = segments[i];
                if (segment != null && segment.Span.StartFrame == startFrame) return i;
            }
            return -1;
        }

        public static bool TryFind(List<BeatSegment> segments, int startFrame, out BeatSegment segment)
        {
            var index = FindIndexByStart(segments, startFrame);
            segment = index >= 0 ? segments[index] : null;
            return index >= 0;
        }

        /// <summary> Where a segment starting on this frame belongs, keeping the list sorted. </summary>
        public static int FindInsertIndex(List<BeatSegment> segments, int startFrame)
        {
            if (segments == null) return 0;

            for (var i = 0; i < segments.Count; i++)
            {
                var segment = segments[i];
                if (segment == null || segment.Span.StartFrame < startFrame) continue;
                return i;
            }
            return segments.Count;
        }

        public static void InsertSorted(List<BeatSegment> segments, BeatSegment segment)
        {
            if (segments == null || segment == null) return;
            segments.Insert(FindInsertIndex(segments, segment.Span.StartFrame), segment);
        }

        /// <summary>
        /// Does this span collide with a segment other than <paramref name="ignoreIndex"/>. The
        /// exclusion is what lets an edit ask "would my new span be legal" without its own current
        /// span answering yes.
        /// </summary>
        public static bool OverlapsAny(List<BeatSegment> segments, in FrameSpan span, int ignoreIndex = -1)
        {
            if (segments == null) return false;

            for (var i = 0; i < segments.Count; i++)
            {
                if (i == ignoreIndex) continue;

                var segment = segments[i];
                if (segment != null && segment.Span.Overlaps(span)) return true;
            }
            return false;
        }

        /// <summary>
        /// The first frame at or after <paramref name="startFrame"/> that no segment covers, or
        /// <see cref="FrameRules.NoFrame"/> when there is none before the level ends. What "create a segment at the playhead" needs
        /// when the playhead happens to sit inside a segment already: refusing outright reads as a
        /// dead button, and creating one somewhere unrelated would be worse.
        /// </summary>
        public static int FindFreeStart(List<BeatSegment> segments, int startFrame, int levelFrameDuration)
        {
            if (startFrame < FrameRules.MinFrame) startFrame = FrameRules.MinFrame;

            // Every step lands on some segment's EndFrame, so the loop can run at most once per
            // segment - a covering segment can never be found twice.
            var guard = segments?.Count ?? 0;
            for (var i = 0; i <= guard; i++)
            {
                if (startFrame > FrameRules.LastFrameOf(levelFrameDuration)) return FrameRules.NoFrame;
                if (!TryGetCovering(segments, startFrame, out var covering)) return startFrame;

                startFrame = covering.Span.EndFrame;
            }
            return FrameRules.NoFrame;
        }

        /// <summary> The segment covering this frame, if any. </summary>
        public static bool TryGetCovering(List<BeatSegment> segments, int frame, out BeatSegment segment)
        {
            segment = null;
            if (segments == null) return false;

            for (var i = 0; i < segments.Count; i++)
            {
                var candidate = segments[i];
                if (candidate == null || !candidate.Span.Contains(frame)) continue;

                segment = candidate;
                return true;
            }
            return false;
        }

        /// <summary>
        /// The largest span starting at <paramref name="startFrame"/> that fits before the next
        /// segment and before the level's end, or false when the frame is already covered. What a
        /// "create a segment here" gesture needs, so a fresh segment never lands illegal.
        /// </summary>
        public static bool TryBuildFreeSpan(List<BeatSegment> segments, int startFrame, int frameDuration,
            int levelFrameDuration, out FrameSpan span)
        {
            span = default;
            if (startFrame < FrameRules.MinFrame || levelFrameDuration <= 0) return false;

            var end = startFrame + (frameDuration > 0 ? frameDuration : 1);
            var levelEnd = FrameRules.EndBoundaryOf(levelFrameDuration);
            if (end > levelEnd) end = levelEnd;

            if (segments != null)
            {
                for (var i = 0; i < segments.Count; i++)
                {
                    var segment = segments[i];
                    if (segment == null) continue;

                    var other = segment.Span;
                    if (other.Contains(startFrame)) return false; // the frame itself is taken
                    if (other.StartFrame > startFrame && other.StartFrame < end) end = other.StartFrame;
                }
            }

            if (end <= startFrame) return false;

            span = FrameSpan.FromBounds(startFrame, end);
            return true;
        }
    }
}
