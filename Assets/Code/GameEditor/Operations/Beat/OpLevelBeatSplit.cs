using BH.Core;
using BH.Core.Utils;
using BH.GameEditor.Base;
using BH.GameEditor.Utils;
using BH.GameEditor.Values;
using BH.SDK.Models;
using BH.SDK.Models.Events;
using BH.SDK.Rules;
using BH.SDK.Utils;
using BH.Shared.Logging;

namespace BH.GameEditor.Operations.Beat
{
    // Scissors, beat half: Offset is relative to a segment's OWN start, so the right half needs its own
    // number for the grid to keep its frames. A mistake is invisible (evenly spaced, off the music): hence a
    // tested static.

    /// <summary> Cuts one beat segment in two at a frame, keeping both halves on the same grid. </summary>
    public class OpLevelBeatSplit : LevelEditorOperation
    {
        public int StartFrame;
        public int CutFrame;

        private OperationValueCached<BeatSegment> _rightCache;
        private bool _applied;

        public override string OperationNameKey => "op_level_beat_split";

        public void Init(int startFrame, int cutFrame)
        {
            StartFrame = startFrame;
            CutFrame = cutFrame;
        }

        public override void Reset()
        {
            StartFrame = FrameRules.NoFrame;
            CutFrame = FrameRules.NoFrame;
            _rightCache.Reset();
            _applied = false;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            _applied = false;

            var beats = level.Game.Events.Beats;
            var index = BeatSegmentUtils.FindIndexByStart(beats, StartFrame);
            if (index < 0) return;

            var segment = beats[index];
            var authored = segment.Span;
            if (ObjectSplitMath.Classify(authored, CutFrame) != SplitSide.Both)
            {
                BHLogger.LogWarning($"Frame {CutFrame} is not inside beat segment {authored} - nothing to cut.");
                return;
            }
            if (beats.Count >= LevelRules.MaxBeatEvents)
            {
                BHLogger.LogWarning($"Level already holds {LevelRules.MaxBeatEvents} beat segments - not cutting.");
                return;
            }

            ObjectSplitMath.SplitSpan(authored, CutFrame, out var left, out var rightSpan);

            BeatSegment right;
            if (_rightCache.Initialized) right = _rightCache.Get();
            else
            {
                right = segment.Copy();
                right.Span = rightSpan;
                right.Offset = SplitOffset(segment.Offset, authored.StartFrame, CutFrame,
                    BeatMath.FramesPerBeat(segment.BPM, level.Settings.Fps));
                _rightCache.Set(right);
            }

            segment.Span = left;
            BeatSegmentUtils.InsertSorted(beats, right);
            _applied = true;
        }

        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!_applied || !_rightCache.Initialized) return;

            var beats = level.Game.Events.Beats;
            var right = _rightCache.Get();

            var rightIndex = BeatSegmentUtils.FindIndexByStart(beats, right.Span.StartFrame);
            if (rightIndex >= 0) beats.RemoveAt(rightIndex);

            if (BeatSegmentUtils.TryFind(beats, StartFrame, out var segment))
                segment.Span = segment.Span.WithEnd(right.Span.EndFrame);
        }

        /// <summary>
        /// The right half's phase: the same grid, measured from its own start instead of the left
        /// half's. Normalized into one beat, so the number stays readable however far the cut is.
        /// </summary>
        public static float SplitOffset(float offset, int startFrame, int cutFrame, float framesPerBeat)
        {
            if (framesPerBeat <= 0f) return offset;
            return BeatMath.NormalizeOffset(offset - (cutFrame - startFrame), framesPerBeat);
        }
    }
}
