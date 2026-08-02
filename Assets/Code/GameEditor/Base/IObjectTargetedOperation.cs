using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Base
{
    // Exposes which ObjectId an operation targets without needing its closed generic type -
    // implemented by EditObjectOperation<,> and every direct LevelEditorOperation subclass that
    // edits a single existing object by id. Lets LevelEditor.ResyncIfPrefabScoped detect "this edit
    // changed a PrefabObject placement's own fields directly" (e.g. dragging it in the level's own
    // timeline) so it can resync that placement's materialized children, without every such
    // operation needing its own case in that switch.
    public interface IObjectTargetedOperation
    {
        ObjectId TargetObjectId { get; }
    }
}
