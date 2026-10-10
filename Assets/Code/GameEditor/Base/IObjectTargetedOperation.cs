using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Base
{
    // Which ObjectId an operation targets, without its closed generic type. Lets ResyncIfPrefabScoped see
    // "a PrefabObject placement's own fields changed" and resync its copies, with no per-operation case.
    public interface IObjectTargetedOperation
    {
        ObjectId TargetObjectId { get; }
    }
}
