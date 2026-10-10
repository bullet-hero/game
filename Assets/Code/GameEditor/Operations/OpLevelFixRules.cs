using BH.GameEditor.Base;

namespace BH.GameEditor.Operations
{
    // Commit of a rule-analysis session (LevelRulesService): repairs write by reflection, so the session runs
    // on a COPY and lands as one whole-aggregate swap (LevelSnapshotOperation, which states its limit).

    /// <summary> Replaces the whole level and its metadata with a repaired snapshot, in one step. </summary>
    public class OpLevelFixRules : LevelSnapshotOperation
    {
        public override string OperationNameKey => "op_level_fix_rules";
    }
}
