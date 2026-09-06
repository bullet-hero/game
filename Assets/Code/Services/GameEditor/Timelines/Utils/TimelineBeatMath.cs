using System.Collections.Generic;
using BH.SDK.Models.Events;
using BH.SDK.Models.Primitives;
using BH.SDK.Utils;
using UnityEngine;

namespace BH.Services.GameEditor.Timelines.Utils
{
    // The beat-grid twin of TimelineMarkerMath, and it carries the same rule that file's header
    // states: a marker - and now a beat - is a LEVEL frame, while a timeline may draw in some other
    // space entirely. Local rebases into the bound thing's own span and DROPS what falls outside it,
    // because a beat the selection cannot reach does not exist on that timeline; it is not merely
    // scrolled off.
    //
    // Two consumers must stay in lockstep with each other, exactly as the marker pair does: what is
    // DRAWN (a view's beat source) and what a drag SNAPS to (its CollectSnapFrames). Both go through
    // here, so a division or a phase can only be applied in one place.

    /// <summary>
    /// Turns the level's beat segments into what one timeline can draw or snap to.
    /// </summary>
    public static class TimelineBeatMath
    {
        /// <summary>
        /// Grid lines in level-frame space, for the timelines whose own space that already is
        /// (Level/Audio/Events). <paramref name="fromFrame"/>/<paramref name="toFrame"/> bound the
        /// visible range - a whole level's grid is far more lines than any viewport shows.
        /// </summary>
        public static void CollectGlobal(IReadOnlyList<BeatSegment> segments, int framerate, int division,
            int fromFrame, int toFrame, List<TimelineBeat> destination)
        {
            destination.Clear();
            if (segments == null) return;

            for (var i = 0; i < segments.Count; i++)
                Append(segments[i], framerate, division, fromFrame, toFrame, destination);
        }

        /// <summary>
        /// The same grid rebased into a bound object's/track's own span, dropping every line outside
        /// it (LocalTimelineView draws one thing's lifetime, so that is all its frame space holds).
        /// </summary>
        public static void CollectLocal(IReadOnlyList<BeatSegment> segments, int framerate, int division,
            in FrameSpan span, List<TimelineBeat> destination)
        {
            destination.Clear();
            if (segments == null) return;

            for (var i = 0; i < segments.Count; i++)
                Append(segments[i], framerate, division, span.StartFrame, span.EndFrame, destination);

            // Rebased in place rather than through a second list: this runs inside a Draw, and a
            // per-frame allocation here is exactly what every drawer in this folder avoids.
            var write = 0;
            for (var i = 0; i < destination.Count; i++)
            {
                var beat = destination[i];

                // Contains is half-open, matching what the local timeline actually draws, and it is
                // also what guards ToLocalFrame against a negative result.
                if (!span.Contains(beat.Frame)) continue;

                destination[write++] = new TimelineBeat(span.ToLocalFrame(beat.Frame), beat.IsDownbeat, beat.Color);
            }
            destination.RemoveRange(write, destination.Count - write);
        }

        /// <summary> Just the frames, for a drag's snap candidates - the drawing half's colors and
        /// downbeat flags are of no use to a magnet. </summary>
        public static void CollectFrames(IReadOnlyList<BeatSegment> segments, int framerate, int division,
            int fromFrame, int toFrame, List<int> destination)
        {
            if (segments == null || destination == null) return;
            BeatMath.CollectBeats(segments, framerate, division, fromFrame, toFrame, destination);
        }

        private static void Append(BeatSegment segment, int framerate, int division,
            int fromFrame, int toFrame, List<TimelineBeat> destination)
        {
            if (segment == null) return;

            var frames = FrameBuffer;
            frames.Clear();
            BeatMath.CollectSegment(segment, framerate, division, fromFrame, toFrame, frames);
            if (frames.Count == 0) return;

            var color = ToColor(segment);
            var perBar = segment.BeatsPerBar * (division < 1 ? 1 : division);

            // Which grid line a downbeat is depends on where the segment's own first beat sits, not
            // on where collection happened to start - so the index is recovered from the frame rather
            // than counted from the first line inside the viewport.
            var framesPerLine = BeatMath.FramesPerBeat(segment.BPM, framerate) / (division < 1 ? 1 : division);
            var origin = segment.Span.StartFrame + segment.Offset;

            for (var i = 0; i < frames.Count; i++)
            {
                var frame = frames[i];
                var index = framesPerLine > 0f ? Mathf.RoundToInt((frame - origin) / framesPerLine) : 0;

                // A grid line before the segment's own first beat has a negative index, and C#'s
                // remainder keeps the sign - which would make every bar boundary on that side miss.
                var inBar = index % perBar;
                if (inBar < 0) inBar += perBar;

                destination.Add(new TimelineBeat(frame, perBar <= 1 || inBar == 0, color));
            }
        }

        private static Color ToColor(BeatSegment segment)
        {
            var color4 = segment.Color4;
            return color4 == null
                ? Color.white
                : new Color(color4.R, color4.G, color4.B, color4.A);
        }

        // One shared scratch list: every caller here runs on the UI thread inside a single Draw or a
        // single gesture, so it is never re-entered - the same assumption TimelineItemsDrawer makes
        // about its own query buffer.
        private static readonly List<int> FrameBuffer = new();
    }
}
