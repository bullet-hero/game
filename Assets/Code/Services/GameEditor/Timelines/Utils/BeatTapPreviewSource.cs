using System.Collections.Generic;
using BH.SDK.Models.Events;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;

namespace BH.Services.GameEditor.Timelines.Utils
{
    // A SECOND ITimelineBeatSource, not a mode of TimelineBeatBinding: that one also answers what a drag
    // SNAPS to, and a provisional grid must never be a snap candidate. Lines come from TimelineBeatMath over
    // a one-element segment list, so "the ghost is what you get" is structural.

    /// <summary> The provisional beat grid a pending tap fit describes. </summary>
    public sealed class BeatTapPreviewSource : ITimelineBeatSource
    {
        // Whole beats, exactly like TimelineBeatBinding: the preview has to be comparable to the
        // grid it is predicting, line for line.
        private const int Division = 1;

        // Dimmed, so a provisional grid never reads as an authored one. BeatGridDrawer takes its
        // opacity from its Config, but the per-line colour comes from the segment - which is the
        // only lever a source has, and the right one: the preview is one segment's worth of lines.
        private static readonly Color4Value PreviewColor = new(0.45f, 0.85f, 1f, 1f);

        private readonly List<TimelineBeat> _beats = new();
        private readonly List<BeatSegment> _segments = new(1);
        private int _version;

        int ITimelineBeatSource.BeatVersion => _version;
        IReadOnlyList<TimelineBeat> ITimelineBeatSource.Beats => _beats;

        /// <summary> True while a fit is being previewed - the window uses it to decide whether the
        /// readout is describing something or apologising for nothing. </summary>
        public bool HasPreview => _beats.Count > 0;

        /// <summary>
        /// Shows the grid a fit describes. <paramref name="span"/> is where it would land: the fit's
        /// own span when the taps would create a segment, or the selected segment's span when they
        /// would re-tempo it instead - the same two destinations
        /// <see cref="Utils.BeatCommitPolicy"/> chooses between.
        /// </summary>
        public void SetFit(in FrameSpan span, float bpm, float offset, int framerate)
        {
            _segments.Clear();
            _segments.Add(new BeatSegment(span, bpm, offset, SDK.Rules.LevelRules.DefaultBeatsPerBar,
                string.Empty, PreviewColor));

            TimelineBeatMath.CollectGlobal(_segments, framerate, Division,
                span.StartFrame, span.EndFrame, _beats);

            unchecked { _version++; }
        }

        public void Clear()
        {
            if (_beats.Count == 0) return;

            _beats.Clear();
            _segments.Clear();
            unchecked { _version++; }
        }
    }
}
