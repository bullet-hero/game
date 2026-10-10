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

    // A drop onto a row is a REPARENT; the rules are plain ids over an IObjectScope (EditMode-testable).
    // Refused: onto itself, onto a descendant (a cycle is silence at runtime), onto the current parent, past
    // MaxObjectDepth. Reserved parents (camera -1, player -2, PrefabRoot -3): Docs/Editor/EDITOR_VIEWS.md.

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
