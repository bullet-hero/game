using BH.GameEditor.Base;

namespace BH.GameEditor.Operations
{
    // Commit of a Raw editing session (RawEditService): reflection writes with structural edits, no per-field
    // decomposition or incremental LevelState path. Like OpLevelFixRules, under its own name key.

    /// <summary> Replaces the whole level and its metadata with a raw-edited snapshot, in one step. </summary>
    public class OpLevelRawEdit : LevelSnapshotOperation
    {
        public override string OperationNameKey => "op_level_raw_edit";
    }
}
