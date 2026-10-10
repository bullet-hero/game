using BH.Core;
using BH.GameEditor.Base;
using BH.GameEditor.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.Shared.Logging;
using BH.SDK.Rules;

namespace BH.GameEditor.Operations.Beat
{
    // One operation for dragging the clip, its edge and the inspector numbers, as OpLevelAudioTrackSpan. The
    // phase is NOT compensated when the start moves: Offset is measured from the segment's own start, so the
    // grid travels with it; trimming the start slides it against the audio (a slip fixes that).

    /// <summary> Moves and/or resizes one beat segment. Refuses a span that would overlap another. </summary>
    public class OpLevelBeatSpan : LevelEditorOperation
    {
        public int StartFrame;
        public FrameSpan Span;

        private FrameSpan _previousSpan;
        private bool _applied;

        public override string OperationNameKey => "op_level_beat_span";

        public override bool WasRefused => !_applied;

        public void Init(int startFrame, FrameSpan span)
        {
            StartFrame = startFrame;
            Span = span;
        }

        public override void Reset()
        {
            StartFrame = FrameRules.NoFrame;
            Span = default;
            _previousSpan = default;
            _applied = false;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            _applied = false;

            var beats = level.Game.Events.Beats;
            var index = BeatSegmentUtils.FindIndexByStart(beats, StartFrame);
            if (index < 0) return;

            var segment = beats[index];
            if (segment.Span.Equals(Span)) return;

            if (BeatSegmentUtils.OverlapsAny(beats, Span, index))
            {
                BHLogger.LogWarning($"Beat segment {Span} would overlap another one - span unchanged.");
                return;
            }

            _previousSpan = segment.Span;
            segment.Span = Span;
            _applied = true;

            // The list is kept sorted by start and this edit can change one, so the segment is
            // reinserted rather than left where it was.
            beats.RemoveAt(index);
            BeatSegmentUtils.InsertSorted(beats, segment);
        }

        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!_applied) return;

            var beats = level.Game.Events.Beats;
            var index = BeatSegmentUtils.FindIndexByStart(beats, Span.StartFrame);
            if (index < 0) return;

            var segment = beats[index];
            segment.Span = _previousSpan;

            beats.RemoveAt(index);
            BeatSegmentUtils.InsertSorted(beats, segment);
        }
    }
}