using BH.Core;
using BH.GameEditor.Utils;
using BH.SDK.Models;

namespace BH.GameEditor.Base
{
    // Whole-aggregate swap for edits with no per-field operation (rule repair, Raw): one decision, one Undo.
    // Level and LevelMeta move together (two files, one authored thing). Limit: RegistryManager is not
    // rebuilt; callers compare resource id sets across the commit and tell the author to reload.

    /// <summary> Replaces the whole level and its metadata with another snapshot, in one step. </summary>
    public abstract class LevelSnapshotOperation : LevelEditorOperation
    {
        private Level _before;
        private Level _after;
        private LevelMeta _beforeMeta;
        private LevelMeta _afterMeta;

        public void Init(Level before, Level after, LevelMeta beforeMeta, LevelMeta afterMeta)
        {
            _before = before;
            _after = after;
            _beforeMeta = beforeMeta;
            _afterMeta = afterMeta;
        }
        public override void Reset()
        {
            _before = null;
            _after = null;
            _beforeMeta = null;
            _afterMeta = null;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
            => Apply(level, meta, ref levelState, _after, _afterMeta);
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
            => Apply(level, meta, ref levelState, _before, _beforeMeta);

        private void Apply(Level level, LevelMeta meta, ref LevelState levelState,
            Level source, LevelMeta sourceMeta)
        {
            if (source == null || sourceMeta == null) return;

            // RemoveLevel reads the level it is tearing down (its Resources decide which user-defined
            // themes/effects/textures leave LevelState), so it has to run against the OLD model.
            StateBuilder.RemoveLevel(level, ref levelState);

            LevelSnapshotUtils.Apply(level, source);
            LevelSnapshotUtils.Apply(meta, sourceMeta);

            StateBuilder.AddLevel(level, ref levelState);
        }
    }
}
