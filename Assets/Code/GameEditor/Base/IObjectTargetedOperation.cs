using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Base
{
    // Exposes which ObjectId an operation targets without needing its closed generic type -
    // implemented by EditObjectOperation<,> and every direct LevelEditorOperation subclass that
    // edits a single existing object by id. Lets Services.GameEditor's EditorExtensions.Execute
    // redirect an edit to GameData.ActivePlacement's own host scope instead of ActiveObjectScope
    // when the target happens to be Prefab Mode's own active placement - selecting/editing the
    // placement itself (e.g. via PrefabTimelineView's root row) must always work "as if at the
    // level" regardless of which prefab template is currently being edited through it, since the
    // placement lives in that outer scope, not in the template.
    public interface IObjectTargetedOperation
    {
        ObjectId TargetObjectId { get; }
    }
}
