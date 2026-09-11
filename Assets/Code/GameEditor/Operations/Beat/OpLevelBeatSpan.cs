using BH.Core;
using BH.GameEditor.Base;
using BH.GameEditor.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.Shared.Logging;
using BH.SDK.Rules;

namespace BH.GameEditor.Operations.Beat
{
    // One operation for both gestures the timeline offers - dragging the clip and dragging its edge -
    // and for the two numbers in the inspector, exactly like OpLevelAudioTrackSpan. A move and a
    // resize differ only in which edges of the new span moved, and splitting them would make a drag
    // and a typed number two different edits in the undo history.
    //
    // The phase is deliberately NOT compensated when the start moves: Offset is measured from the
    // segment's own start, so moving the segment carries its grid along, which is what "move this
    // section of the song" means. Trimming the start edge does slide the grid against the audio - the
    // author fixes that with a slip, which is the gesture that exists for it.

    /// <summary> Moves and/or resizes one beat segment. Refuses a span that would overlap another. </summary>
    public class OpLevelBeatSpan : LevelEditorOperation
    {
        public int StartFrame;
        public FrameSpan Span;

        private FrameSpan _previousSpan;
        private bool _applied;

        public override string OperationNameKey => "op_level_beat_span";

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
