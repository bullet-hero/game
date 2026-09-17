using System.Collections.Generic;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Primitives;
using BH.SDK.Utils;
using BH.Services.GameEditor.Models;
using BH.Shared.Logging;

namespace BH.Services.GameEditor.Utils
{
    // THE TIMELINE IS A FLAT PROJECTION OF A TREE, and this is the one place that decides which
    // rows of that tree it draws. A timeline row is not nested in anything - its vertical position
    // is the object's effective Layer and nothing else - so "folded" cannot be a property of the
    // drawing here the way it is in a TreeView. It has to be a question asked BEFORE a row exists:
    // does any ancestor of this object have its subtree closed. That is the whole rule.
    //
    // FOLDING NEVER MOVES A CLIP. It only removes rows, so the lane a surviving clip lands on is
    // exactly the lane it would have had - two objects sharing an effective layer still share a row
    // and still overlap there, which is legal authored data and not this file's business.
    //
    // A PLACEMENT NEEDS NO SPECIAL CASE. A materialized child is an ordinary entry in the host
    // scope whose ParentObjectId points at the placement (PrefabMaterializer.RemapParents), so
    // folding the placement folds its contents through the same ancestor walk every other object
    // takes - including a nested placement's own children, which hang off the nested placement.
    // Reading placement.ObjectIds instead would answer only one level.
    public static class TimelineCollapseRules
    {
        // No memoization, and that is a decision rather than an omission: LevelRules.MaxObjectDepth
        // caps a chain at 15, so the walk below is O(objects * 15) with no second dictionary to
        // fill and no dependency on the order Objects happens to enumerate in. Memoizing would need
        // parents visited before children, which a Dictionary does not promise.

        /// <summary> Every object in this scope that some collapsed ancestor hides. </summary>
        public static void CollectHidden(IObjectScope scope, HierarchyExpansion expansion,
            HashSet<ObjectId> into)
        {
            into.Clear();
            if (scope?.Objects == null || expansion == null) return;

            // Nothing is folded at all - the fresh-level case, and the one worth not walking for.
            // It is the MASK that has to be whole now rather than a bool: a mode missing one bit
            // folds every object of that kind, and there is deliberately no matching early-out for
            // an EMPTY mask, since a root has no parent and so is hidden by nothing - telling the
            // roots from the rest still takes the walk.
            if (expansion.EffectiveMask == ObjectTypeMask.All && expansion.ExceptionCount == 0) return;

            foreach (var obj in scope.Objects.Values)
            {
                if (IsHidden(scope, obj.ObjectId, expansion)) into.Add(obj.ObjectId);
            }
        }

        // ONE PLACE RESOLVES A ROW'S KIND, and three surfaces ask through it - the fold glyph, the
        // fold tint and the double-click that folds. Each of them holds an id and nothing else,
        // and the base answer is per kind now, so each resolving the object for itself would be
        // the same lookup written three times and wrong in one of them.

        /// <summary> Whether this row's own subtree is drawn, resolving its kind off the scope.
        /// A row the scope does not know falls back to the kindless answer. </summary>
        public static bool IsExpandedRow(IObjectScope scope, HierarchyExpansion expansion,
            ObjectId objectId)
        {
            if (expansion == null) return false;

            return scope != null && scope.TryGetObject(objectId, out var obj)
                ? expansion.IsExpanded(objectId, obj.GetModelType())
                : expansion.IsExpanded(objectId);
        }

        /// <summary> Whether a collapsed ANCESTOR hides this object. An object's own collapsed
        /// state hides its children, never itself - a folded row still draws. </summary>
        public static bool IsHidden(IObjectScope scope, ObjectId objectId, HierarchyExpansion expansion)
        {
            if (scope?.Objects == null || expansion == null) return false;
            if (!scope.TryGetObject(objectId, out var obj)) return false;

            var parentId = obj.ParentObjectId;
            var guard = scope.Objects.Count + 1;

            while (scope.TryGetObject(parentId, out var parent))
            {
                if (!expansion.IsExpanded(parentId, parent.GetModelType())) return true;

                parentId = parent.ParentObjectId;

                // A cycle is validated (GraphRule.ParentCycle) only where validation runs at all,
                // and the game's own load path skips it - same defensive guard LayerMath keeps.
                if (--guard < 0)
                {
                    BHLogger.LogWarning($"Cycle detected resolving collapse state from {objectId}", null,
                        nameof(TimelineCollapseRules));
                    break;
                }
            }

            return false;
        }

        /// <summary> Ids in this scope that something hangs off. Answers both "does this row get a
        /// fold arrow" and "would folding it hide anything" - the same question, since an object
        /// with no children has nothing to fold. </summary>
        public static void CollectParents(IObjectScope scope, HashSet<ObjectId> into)
        {
            into.Clear();
            if (scope?.Objects == null) return;

            foreach (var obj in scope.Objects.Values)
            {
                var parentId = obj.ParentObjectId;
                // Resolved rather than taken at face value: an unset parent, the camera, the local
                // player and a dangling id are all legal values of that field and none of them is a
                // row this timeline draws. A template's ROOT is, which is the reason this goes
                // through TryGetObject - it is a field, invisible to a plain Objects probe.
                if (scope.TryGetObject(parentId, out _)) into.Add(parentId);
            }
        }

        /// <summary> Whether anything in this scope hangs off that id. The single-object form of
        /// <see cref="CollectParents"/>, for a surface asking about one row rather than all of
        /// them - a context menu opening, a shortcut deciding whether it can do anything. </summary>
        public static bool HasChildren(IObjectScope scope, ObjectId objectId)
        {
            if (scope?.Objects == null) return false;

            foreach (var obj in scope.Objects.Values)
            {
                if (obj.ParentObjectId == objectId) return true;
            }

            return false;
        }

        /// <summary> Unfolds every collapsed ancestor of an object, so that a row for it exists.
        /// The object's own state is left alone - revealing something is not unfolding it. </summary>
        public static bool ExpandAncestors(IObjectScope scope, ObjectId objectId,
            HierarchyExpansion expansion)
        {
            if (scope?.Objects == null || expansion == null) return false;
            if (!scope.TryGetObject(objectId, out var obj)) return false;

            var changed = false;
            var parentId = obj.ParentObjectId;
            var guard = scope.Objects.Count + 1;

            while (scope.TryGetObject(parentId, out var parent))
            {
                if (!expansion.IsExpanded(parentId, parent.GetModelType()))
                {
                    expansion.Set(parentId, parent.GetModelType(), true);
                    changed = true;
                }

                parentId = parent.ParentObjectId;

                if (--guard < 0)
                {
                    BHLogger.LogWarning($"Cycle detected expanding ancestors of {objectId}", null,
                        nameof(TimelineCollapseRules));
                    break;
                }
            }

            return changed;
        }
    }
}