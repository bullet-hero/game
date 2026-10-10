using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Base
{
    // Which Prefab TEMPLATE an operation edited as a RESOURCE (not via Prefab Mode), so it reaches
    // ResyncIfPrefabScoped. A template's Root is copied into every placement: renaming a template renames
    // its placements, and without this they would not hear of it until the next unrelated resync.
    public interface IPrefabTargetedOperation
    {
        PrefabId TargetPrefabId { get; }
    }
}
