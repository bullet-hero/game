using BH.Core;
using BH.GameEditor.Base;
using BH.GameEditor.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Events;
using BH.SDK.Rules;

namespace BH.GameEditor.Operations.Beat
{
    /// <summary> Removes one beat segment, keeping the instance itself so Undo puts back what was
    /// there rather than a rebuilt equivalent. </summary>
    public class OpLevelBeatRemove : LevelEditorOperation
    {
        public int StartFrame;

        private BeatSegment _removed;

        public override string OperationNameKey => "op_level_beat_remove";

        public void Init(int startFrame) => StartFrame = startFrame;

        public override void Reset()
        {
            StartFrame = FrameRules.NoFrame;
            _removed = null;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var beats = level.Game.Events.Beats;
            var index = BeatSegmentUtils.FindIndexByStart(beats, StartFrame);
            if (index < 0) return;

            _removed = beats[index];
            beats.RemoveAt(index);
        }

        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (_removed == null) return;
            BeatSegmentUtils.InsertSorted(level.Game.Events.Beats, _removed);
        }
    }
}
