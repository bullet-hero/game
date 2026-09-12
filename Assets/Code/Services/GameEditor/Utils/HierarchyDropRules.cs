using BH.Core.Utils;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Primitives;

namespace BH.Services.GameEditor.Utils
{
    /// <summary> What dropping a dragged row onto a target row would do. </summary>
    public enum HierarchyDrop : byte
    {
        /// <summary>Nothing: the drop is refused and the gesture ends where it started.</summary>
        Refused = 0,

        /// <summary>The dragged objects become children of the target row's object.</summary>
        Reparent = 1,

        /// <summary>The dragged objects lose their parent - dropped on empty space.</summary>
        Unparent = 2,
    }

    // DRAGGING A ROW ONTO ANOTHER IS A REPARENT, and every rule deciding whether one is allowed lives
    // here rather than in the view, for the reason `EditorInputRoles` gives about itself: a rule
    // written against a PointerDownEvent and a TreeView cannot be tested at all, while these are
    // plain ids over an IObjectScope and every case below is one assertion.
    //
    // FOUR THINGS ARE REFUSED, and only the first is obvious:
    //
    //   - Dropping something on ITSELF, which is not an edit.
    //   - Dropping a parent onto its own descendant, which would make a cycle. The runtime walks a
    //     parent chain into a fixed-size stack, so a cycle is not a crash but silence - the chain
    //     simply runs out and composes against whatever it reached.
    //   - Dropping onto the parent it ALREADY has. `OpLevelObjectParent` would happily record it,
    //     costing an undo step that changes nothing.
    //   - A chain the move would push past `LevelRules.MaxObjectDepth`. The operation refuses that
    //     one itself and says so in the log, but a gesture that looks accepted and then does nothing
    //     is worse than one that never highlighted the row - so it is answered here as well.
    //
    // THE RESERVED PARENTS ARE REAL TARGETS, and each is legal in exactly one scope. The camera (-1)
    // and the local player (-2) are rows in this tree and legal parents at level scope, which is why
    // the test is `IsValidParent` rather than `IsValid` - but only OUTSIDE Prefab Mode: both are
    // level-runtime objects a template's inner object cannot reach, and `RuleParentObjectIdValid`
    // rejects them there. `PrefabRoot` (-3) is the exact mirror: it names `Prefab.Root`, a real
    // object, and is accepted INSIDE a template and refused at level scope. It used to be refused
    // everywhere, on the grounds that an empty-space drop already produced the same reference -
    // which was true while the root was a sentinel and is no longer the point: the root has a row of
    // its own now, and dropping onto a row has to mean what the row is.

    /// <summary> Which reparent a hierarchy drag-and-drop would perform, if any. </summary>
    public static class HierarchyDropRules
    {
        /// <summary> What dropping <paramref name="draggedId"/> onto the row holding
        /// <paramref name="targetId"/> does. <see cref="ObjectId.Null"/> as the target is the empty
        /// space below the rows, i.e. "no parent". </summary>
        public static HierarchyDrop Resolve(IObjectScope scope, ObjectId draggedId, ObjectId targetId,
            bool prefabMode)
        {
            if (scope?.Objects == null) return HierarchyDrop.Refused;
            if (!draggedId.IsValid()) return HierarchyDrop.Refused; // only authored content moves
            if (!scope.Objects.TryGetValue(draggedId, out var dragged) || dragged == null)
                return HierarchyDrop.Refused;

            if (!targetId.IsNotNull())
                return dragged.ParentObjectId.IsNotNull() ? HierarchyDrop.Unparent : HierarchyDrop.Refused;

            if (draggedId == targetId) return HierarchyDrop.Refused;
            if (dragged.ParentObjectId == targetId) return HierarchyDrop.Refused;
            if (!targetId.IsValidParent()) return HierarchyDrop.Refused; // an inframe row is not content

            if (!targetId.IsValid())
            {
                // A reserved parent. It is not in scope.Objects, so neither the cycle test nor the
                // depth test has anything to walk - and neither can fail: nothing is parented to an
                // object that sits above every object.
                if (targetId == ObjectId.PrefabRoot)
                    return prefabMode ? HierarchyDrop.Reparent : HierarchyDrop.Refused;

                return prefabMode ? HierarchyDrop.Refused : HierarchyDrop.Reparent;
            }

            if (!scope.Objects.ContainsKey(targetId)) return HierarchyDrop.Refused;

            // Non-zero means the dragged object is somewhere on the target's own parent chain, i.e.
            // the target is inside what is being moved.
            if (HierarchyMath.GetDistanceToAncestor(scope, targetId, draggedId) != 0)
                return HierarchyDrop.Refused;

            if (HierarchyMath.WouldExceedDepth(scope, draggedId, targetId)) return HierarchyDrop.Refused;

            return HierarchyDrop.Reparent;
        }

        /// <summary> Whether one of the dragged objects is carried by another one of them - a child
        /// dragged alongside its own parent moves with it, so reparenting it as well would tear the
        /// subtree apart and cost a second, invisible undo step. </summary>
        public static bool IsCarriedBy(IObjectScope scope, ObjectId objectId, ObjectId otherId)
            => objectId != otherId && HierarchyMath.GetDistanceToAncestor(scope, objectId, otherId) != 0;
    }
}
