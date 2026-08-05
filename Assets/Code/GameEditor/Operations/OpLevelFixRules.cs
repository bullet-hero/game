using BH.Core;
using BH.GameEditor.Base;
using BH.GameEditor.Utils;
using BH.SDK.Models;

namespace BH.GameEditor.Operations
{
    // The commit step of a rule-analysis session (Services.GameEditor's LevelRulesService). A rule
    // repair writes straight through reflection to whatever property it guards, so there is no
    // per-field operation to route it through and no realistic way to synthesise one for all 40
    // rules. Instead the session runs on a COPY of the level, and the whole batch lands here as a
    // single whole-aggregate swap - which also matches how an author thinks about it ("fix my level"
    // is one decision, not forty), and keeps one Undo enough to take it all back.
    //
    // Level and LevelMeta move together because they are analyzed together: they are two files but
    // one authored thing, and committing only half of a repaired pair would leave the level in a
    // state neither the author nor the analyzer ever saw.
    //
    // Known limit: RegistryManager (textures/fonts/audio) is NOT rebuilt here. No rule creates or
    // deletes a resource, but RuleDictionaryKeyMatches can re-file one under a different id, which
    // would leave the registry's id map stale. LevelRulesService compares the resource id sets across
    // the commit and warns the author to reload the level if they differ - a wrong-but-visible
    // texture beats a synchronous operation trying to await a disk reload.

    /// <summary> Replaces the whole level and its metadata with a repaired snapshot, in one step. </summary>
    public class OpLevelFixRules : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_fix_rules";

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
