using System.Collections.Generic;
using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Base
{
    // THE OBJECTS AN OPERATION MOVED WITHOUT NAMING THEM, and that is a different question from
    // IObjectTargetedOperation's. That one answers "which object did the author point at"; this one
    // answers "which others went with it" - the descendants a move translates along with its target
    // (see OpLevelObjectMove.CollectCarried).
    //
    // LevelEditor.ResyncIfPrefabScoped needs both, because a PLACEMENT among those descendants had
    // its materialization anchor moved exactly like a directly dragged one would
    // (PrefabMaterializer.ApplyPlacementFrameOffset reads placement.Span.StartFrame), and nothing
    // else re-writes its copies. Dragging the placement itself was covered; dragging a GROUP that
    // merely HOLDS placements was not, so the copies stayed on the frames the placement used to
    // occupy while Frame2Id already answered with the new ones. Pulled RIGHT that only slid every
    // copy's animation against itself; pulled LEFT by as little as one frame it drew an anchored
    // copy before its own start, which is the "Frame must be at least 1" assertion out of
    // BuildInstancesJob - every frame, for the rest of the session.

    /// <summary> An operation that also moved objects it does not name as its target. </summary>
    public interface ICarryingOperation
    {
        /// <summary> The descendants this operation moved along with its target - valid right after
        /// a Redo or an Undo, which is when LevelEditor reads it. </summary>
        IReadOnlyList<ObjectId> CarriedObjectIds { get; }
    }
}
