using System;
using System.Collections.Generic;
using System.Globalization;
using BH.SDK.Agent;

namespace BH.Services.GameEditor.Agent.Music
{
    /// <summary> One beat of a <see cref="MusicGrid"/>: where it falls, where the next one of its segment
    /// falls (or the segment ends), and its numbers. </summary>
    public readonly struct MusicBeat
    {
        public readonly int Frame;
        public readonly int End;
        public readonly int Bar;
        public readonly int BeatInBar;
        public readonly int GlobalBeat;
        public readonly int Segment;

        public MusicBeat(int frame, int end, int bar, int beatInBar, int globalBeat, int segment)
        {
            Frame = frame;
            End = end;
            Bar = bar;
            BeatInBar = beatInBar;
            GlobalBeat = globalBeat;
            Segment = segment;
        }

        /// <summary> <c>17.3</c>. </summary>
        public string BarBeat => Bar.ToString(CultureInfo.InvariantCulture) + "." +
                                 BeatInBar.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary> The beats of a grid one by one, in frame order, with the numbering <see cref="MusicGrid"/>
    /// gives them. </summary>
    public static class MusicBeats
    {
        /// <summary> Every beat whose frame lies in [<paramref name="from"/>, <paramref name="to"/>].
        /// </summary>
        public static List<MusicBeat> Between(MusicGrid grid, int from, int to)
        {
            var beats = new List<MusicBeat>();
            if (grid == null) return beats;

            for (var s = 0; s < grid.Segments.Count; s++)
            {
                var segment = grid.Segments[s];
                if (segment.Span.EndFrame <= from || segment.Span.StartFrame > to) continue;

                var first = Math.Max(segment.FirstIndex, IndexAtOrAfter(segment, from));
                for (var index = first; index <= segment.LastIndex; index++)
                {
                    var frame = segment.FrameOfIndex(index);
                    if (frame > to) break;
                    if (frame < from) continue;
                    beats.Add(Make(segment, s, index));
                }
            }

            return beats;
        }

        /// <summary> The beat nearest to <paramref name="frame"/> within the segment that covers it, and how
        /// far the frame is from it (positive after it). False when no segment covers the frame. </summary>
        public static bool TryNearest(MusicGrid grid, int frame, out MusicBeat beat, out int delta)
        {
            beat = default;
            delta = 0;
            if (grid == null) return false;

            for (var s = 0; s < grid.Segments.Count; s++)
            {
                var segment = grid.Segments[s];
                if (!segment.Span.Contains(frame)) continue;

                var guess = IndexAtOrAfter(segment, frame);
                var best = -1;
                var bestDistance = int.MaxValue;
                for (var index = guess - 1; index <= guess + 1; index++)
                {
                    if (index < segment.FirstIndex || index > segment.LastIndex) continue;
                    var distance = Math.Abs(frame - segment.FrameOfIndex(index));
                    if (distance >= bestDistance) continue;
                    bestDistance = distance;
                    best = index;
                }

                if (best < 0) return false;
                beat = Make(segment, s, best);
                delta = frame - beat.Frame;
                return true;
            }

            return false;
        }

        private static int IndexAtOrAfter(MusicGridSegment segment, int frame)
        {
            var index = (int)Math.Ceiling((frame - segment.Span.StartFrame - segment.Offset) / segment.FramesPerBeat);
            while (index > int.MinValue + 1 && segment.FrameOfIndex(index - 1) >= frame) index--;
            while (segment.FrameOfIndex(index) < frame) index++;
            return index;
        }

        private static MusicBeat Make(MusicGridSegment segment, int segmentIndex, int index)
        {
            var perBar = segment.BeatsPerBar;
            var barOfIndex = FloorDiv(index, perBar);
            var bar = segment.FirstBar + barOfIndex - FloorDiv(segment.FirstIndex, perBar);
            var end = index < segment.LastIndex ? segment.FrameOfIndex(index + 1) : segment.Span.EndFrame;
            return new MusicBeat(segment.FrameOfIndex(index), end, bar, index - barOfIndex * perBar + 1,
                segment.FirstBeat + index - segment.FirstIndex, segmentIndex);
        }

        private static int FloorDiv(int value, int divisor)
        {
            var quotient = value / divisor;
            return value % divisor != 0 && (value < 0) != (divisor < 0) ? quotient - 1 : quotient;
        }
    }
}
