using System.Collections.Generic;

namespace BH.GameEditor.Base
{
    // Children of an operation that is several applied as one undo step, readable without its concrete type.
    // Consumers: ResyncIfPrefabScoped (the children carry the target identity, not the group) and
    // OperationPool.Release (children go back to their pools before the group is reset).
    public interface ICompositeOperation
    {
        IReadOnlyList<LevelEditorOperation> Children { get; }
    }
}
