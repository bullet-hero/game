using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Base
{
    // Exposes which Prefab TEMPLATE an operation edited, for operations that edit one as a RESOURCE
    // rather than through Prefab Mode - so they reach LevelEditor.ResyncIfPrefabScoped the way a
    // scoped edit does. IObjectTargetedOperation's sibling, and the third case in that method.
    //
    // It exists because a template's own Root is template-owned data that every placement carries a
    // copy of: renaming a template renames its placements, so an edit that used to touch nothing
    // outside Level.Resources now has to fan out. Without this, OpLevelUpdatePrefabResource would
    // write a name no placement ever heard about until the next unrelated resync.
    public interface IPrefabTargetedOperation
    {
        PrefabId TargetPrefabId { get; }
    }
}
