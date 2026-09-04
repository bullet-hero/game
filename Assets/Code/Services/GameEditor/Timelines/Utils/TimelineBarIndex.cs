using System.Collections.Generic;

namespace BH.Services.GameEditor.Timelines.Utils
{
    // Bar and beat NUMBERS are not in the grid, only the beats themselves are - a TimelineBeat knows
    // it is a downbeat and nothing more - so counting them is a walk from the start of the list. That
    // is cheap (a level's whole grid is hundreds to a few thousand beats) but it is not per-redraw
    // cheap, and both the label drawer and the line drawer ask on every one, so it is cached against
    // the source's own version - the same signal BeatGridDrawer already redraws on.
    //
    // ONE INDEX IS SHARED BY BOTH DRAWERS of a timeline, for the reason TimelineBeatBinding is shared:
    // what is labelled and what is drawn under it must come out of one collection rather than two that
    // agree by inspection.

    /// <summary> Bar/beat numbering over a timeline's beat grid, and the thinning a ruler needs. </summary>
    public sealed class TimelineBarIndex
    {
        private readonly ITimelineBeatSource _source;

        private int[] _bars = System.Array.Empty<int>();
        private int[] _beatsInBar = System.Array.Empty<int>();
        private int[] _downbeats = System.Array.Empty<int>();
        private int _downbeatCount;
        private int _version = int.MinValue;
        private int _beatsPerBar = TimelineBarRulerMath.DefaultBeatsPerBar;

        public TimelineBarIndex(ITimelineBeatSource source)
        {
            _source = source;
        }

        /// <summary> Whether the level carries a tempo map at all. A ruler with none falls back to
        /// the plain time format rather than drawing nothing. </summary>
        public bool HasBeats
        {
            get
            {
                Refresh();
                return _source.Beats.Count > 0;
            }
        }

        /// <summary>
        /// The labels one redraw wants, frame-ascending. <paramref name="withBeat"/> says whether the
        /// beat number carries information at this thinning - see
        /// <see cref="TimeTextFormatter.FormatBars"/>. Returns false when the visible range holds no
        /// beats at all, which is the ordinary state of a stretch the tempo map does not cover.
        /// </summary>
        public bool TryCollect(int firstFrame, int lastFrame, float minFrames,
            List<BarLabel> destination, out bool withBeat)
        {
            withBeat = false;
            destination.Clear();

            Refresh();

            var beats = _source.Beats;
            if (beats.Count == 0) return false;

            var first = LowerBound(beats, firstFrame);
            var last = UpperBound(beats, lastFrame);
            if (last < first) return false;

            // Measured one beat wider than the window where the grid allows it, so the thinning does
            // not change as a single beat scrolls in or out of view.
            var framesPerBeat = TimelineBarRulerMath.MeasureFramesPerBeat(beats,
                first > 0 ? first - 1 : first,
                last < beats.Count - 1 ? last + 1 : last);
            if (framesPerBeat <= 0f)
                framesPerBeat = TimelineBarRulerMath.MeasureFramesPerBeat(beats, 0, beats.Count - 1);
            if (framesPerBeat <= 0f) return false;

            var beatStride = TimelineBarRulerMath.SelectStride(minFrames / framesPerBeat);

            if (beatStride >= _beatsPerBar && _downbeatCount > 0)
            {
                var barStride = TimelineBarRulerMath.SelectStride(beatStride / (float)_beatsPerBar);
                CollectBars(beats, first, last, barStride, destination);
                return destination.Count > 0;
            }

            withBeat = true;
            for (var i = first; i <= last; i += beatStride)
                destination.Add(new BarLabel(beats[i].Frame, _bars[i], _beatsInBar[i]));

            return destination.Count > 0;
        }

        // Stepping over the DOWNBEAT list rather than over the beats is what keeps "every fourth bar"
        // meaning four bars in a level whose tempo map changes its metre partway through.
        private void CollectBars(IReadOnlyList<TimelineBeat> beats, int first, int last, int barStride,
            List<BarLabel> destination)
        {
            for (var d = 0; d < _downbeatCount; d += barStride)
            {
                var index = _downbeats[d];
                if (index < first) continue;
                if (index > last) break;

                destination.Add(new BarLabel(beats[index].Frame, _bars[index], _beatsInBar[index]));
            }
        }

        private void Refresh()
        {
            var version = _source.BeatVersion;
            if (version == _version) return;
            _version = version;

            var beats = _source.Beats;
            var count = beats.Count;

            if (_bars.Length < count)
            {
                _bars = new int[count];
                _beatsInBar = new int[count];
                _downbeats = new int[count];
            }

            if (count == 0)
            {
                _downbeatCount = 0;
                _beatsPerBar = TimelineBarRulerMath.DefaultBeatsPerBar;
                return;
            }

            TimelineBarRulerMath.BuildNumbers(beats, _bars, _beatsInBar);
            _beatsPerBar = TimelineBarRulerMath.MeasureBeatsPerBar(beats);

            _downbeatCount = 0;
            for (var i = 0; i < count; i++)
                if (beats[i].IsDownbeat)
                    _downbeats[_downbeatCount++] = i;
        }

        /// <summary> First index whose frame is at or past <paramref name="frame"/>. </summary>
        private static int LowerBound(IReadOnlyList<TimelineBeat> beats, int frame)
        {
            var low = 0;
            var high = beats.Count;
            while (low < high)
            {
                var mid = (low + high) / 2;
                if (beats[mid].Frame < frame) low = mid + 1;
                else high = mid;
            }
            return low;
        }

        /// <summary> Last index whose frame is at or before <paramref name="frame"/>. </summary>
        private static int UpperBound(IReadOnlyList<TimelineBeat> beats, int frame)
        {
            var low = 0;
            var high = beats.Count;
            while (low < high)
            {
                var mid = (low + high) / 2;
                if (beats[mid].Frame <= frame) low = mid + 1;
                else high = mid;
            }
            return low - 1;
        }
    }
}
