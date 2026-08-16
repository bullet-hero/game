using BH.GameEditor.Base;

namespace BH.GameEditor.Operations
{
    // The commit step of a Raw editing session (Services.GameEditor's RawEditService). A Raw session
    // writes by reflection to any [JsonProperty] slot in the model at all, structural edits to
    // collections included, so there is no per-field operation it could be decomposed into - and no
    // incremental LevelState path that covers "an object appeared, a resource left, a polymorphic
    // value changed shape" at once. Same shape as OpLevelFixRules, same reasons, different name key
    // so the undo history says which of the two it was.

    /// <summary> Replaces the whole level and its metadata with a raw-edited snapshot, in one step. </summary>
    public class OpLevelRawEdit : LevelSnapshotOperation
    {
        public override string OperationNameKey => "op_level_raw_edit";
    }
}
