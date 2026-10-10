using System.Collections.Generic;
using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Base
{
    // Objects an operation moved WITHOUT naming them (OpLevelObjectMove.CollectCarried), unlike
    // IObjectTargetedOperation's "which one was pointed at". ResyncIfPrefabScoped needs both: a carried
    // placement's anchor moved, and unresynced its copies sit on old frames (BuildInstancesJob asserts).

    /// <summary> An operation that also moved objects it does not name as its target. </summary>
    public interface ICarryingOperation
    {
        /// <summary> The descendants this operation moved along with its target - valid right after
        /// a Redo or an Undo, which is when LevelEditor reads it. </summary>
        IReadOnlyList<ObjectId> CarriedObjectIds { get; }
    }
}
