using System.Collections.Generic;

namespace BH.GameEditor.Base
{
    // Exposes the children of an operation that is really several operations applied as one undo
    // step, without needing its concrete type - the same role IObjectTargetedOperation plays, and
    // for the same two consumers: LevelEditor.ResyncIfPrefabScoped (a group's children are what
    // carry the IObjectTargetedOperation identity, the group itself deliberately does not) and
    // OperationPool.Release (children have to go back to their own pools before the group is
    // reset). Nothing else in the codebase should need to look inside a composite.
    public interface ICompositeOperation
    {
        IReadOnlyList<LevelEditorOperation> Children { get; }
    }
}
