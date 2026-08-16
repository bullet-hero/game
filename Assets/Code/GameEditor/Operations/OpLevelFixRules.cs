using BH.GameEditor.Base;

namespace BH.GameEditor.Operations
{
    // The commit step of a rule-analysis session (Services.GameEditor's LevelRulesService). A rule
    // repair writes straight through reflection to whatever property it guards, so there is no
    // per-field operation to route it through and no realistic way to synthesise one for all 40
    // rules. Instead the session runs on a COPY of the level, and the whole batch lands here as a
    // single whole-aggregate swap - see LevelSnapshotOperation for the mechanism and its one known
    // limit (RegistryManager is not rebuilt; LevelRulesService warns on a resource-id drift).

    /// <summary> Replaces the whole level and its metadata with a repaired snapshot, in one step. </summary>
    public class OpLevelFixRules : LevelSnapshotOperation
    {
        public override string OperationNameKey => "op_level_fix_rules";
    }
}
