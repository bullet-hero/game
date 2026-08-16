using BH.Core;
using BH.GameEditor.Base;
using BH.GameEditor.Utils;
using BH.GameEditor.Values;
using BH.SDK.Models;
using BH.SDK.Models.Events;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Shared.Logging;

namespace BH.GameEditor.Operations.Beat
{
    // The segment is built ONCE, on the first Redo, and cached from then on - the same
    // "mint once, replay forever" shape CreateObjectOperation and OpLevelPasteObjects use. Rebuilding
    // it per Redo would be visible here even without ids involved: the tap-tempo commit hands over a
    // measured Bpm/Offset, and a rebuild would quietly re-derive them from defaults instead.

    /// <summary> Adds one beat segment. Refuses a span that collides with an existing one - segments
    /// may not overlap (GraphRule.BeatSegmentsOverlap), and refusing is cheaper than authoring a
    /// level that fails validation. </summary>
    public class OpLevelBeatAdd : LevelEditorOperation
    {
        public FrameSpan Span;
        public float Bpm;
        public float Offset;
        public int BeatsPerBar;

        private OperationValueCached<BeatSegment> _cache;
        private bool _refused;

        public override string OperationNameKey => "op_level_beat_add";

        public void Init(FrameSpan span, float bpm, float offset, int beatsPerBar)
        {
            Span = span;
            Bpm = bpm;
            Offset = offset;
            BeatsPerBar = beatsPerBar;
        }
        public void Init(FrameSpan span) =>
            Init(span, LevelRules.DefaultBpm, 0f, LevelRules.DefaultBeatsPerBar);

        public override void Reset()
        {
            Span = default;
            Bpm = LevelRules.DefaultBpm;
            Offset = 0f;
            BeatsPerBar = LevelRules.DefaultBeatsPerBar;
            _cache.Reset();
            _refused = false;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var beats = level.Game.Events.Beats;

            _refused = BeatSegmentUtils.OverlapsAny(beats, Span);
            if (_refused)
            {
                BHLogger.LogWarning($"Beat segment {Span} overlaps an existing one - nothing added.");
                return;
            }
            if (beats.Count >= LevelRules.MaxBeatEvents)
            {
                _refused = true;
                BHLogger.LogWarning($"Level already holds {LevelRules.MaxBeatEvents} beat segments.");
                return;
            }

            BeatSegment segment;
            if (_cache.Initialized) segment = _cache.Get();
            else
            {
                segment = new BeatSegment(Span, Bpm, Offset, BeatsPerBar, string.Empty, new Color4Value());
                _cache.Set(segment);
            }

            BeatSegmentUtils.InsertSorted(beats, segment);
        }

        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (_refused || !_cache.Initialized) return;

            var beats = level.Game.Events.Beats;
            var index = BeatSegmentUtils.FindIndexByStart(beats, _cache.Get().Span.StartFrame);
            if (index >= 0) beats.RemoveAt(index);
        }
    }
}
