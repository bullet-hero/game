using BH.Core;
using BH.GameEditor.Utils;
using BH.SDK.Models;

namespace BH.GameEditor.Base
{
    // Some edits touch so much of the level at once that there is no per-field operation to route them
    // through and no realistic way to synthesise one: a rule-repair session writes by reflection to
    // forty arbitrary properties, a Raw session can add an object, delete a resource, retype a
    // polymorphic value and rewrite a level-global track in one go. Both run on a COPY and land here
    // as a single whole-aggregate swap, which also matches how the author thinks about them ("fix my
    // level", "apply my raw edits" are one decision, not forty) and keeps one Undo enough.
    //
    // Level and LevelMeta move together because they are edited together: two files, one authored
    // thing, and committing half of a pair would leave the level in a state nobody ever saw.
    //
    // Known limit shared by every subclass: RegistryManager (textures/fonts/audio) is NOT rebuilt
    // here, so a batch that re-files a resource under a different id leaves the registry's id map
    // stale. The caller is expected to compare the resource id sets across the commit and tell the
    // author to reload - a wrong-but-visible texture beats a synchronous operation awaiting a disk
    // reload.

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
