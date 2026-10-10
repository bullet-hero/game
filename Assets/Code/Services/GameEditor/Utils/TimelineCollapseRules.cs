using System.Collections.Generic;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Primitives;
using BH.SDK.Utils;
using BH.Services.GameEditor.Models;
using BH.Shared.Logging;

namespace BH.Services.GameEditor.Utils
{
    // The timeline is a flat projection of a tree (a row's position is its effective Layer), so "folded" is a
    // question asked BEFORE a row exists: does any ancestor have its subtree closed. Folding never moves a
    // clip. A placement needs no special case (PrefabMaterializer.RemapParents).
    public static class TimelineCollapseRules
    {
        // No memoization: MaxObjectDepth caps a chain at 15, so the walk is O(objects * 15) with no second
        // dictionary and no dependence on Objects' enumeration order (memoizing needs parents visited first).

        /// <summary> Every object in this scope that some collapsed ancestor hides. </summary>
        public static void CollectHidden(IObjectScope scope, HierarchyExpansion expansion,
            HashSet<ObjectId> into)
        {
            into.Clear();
            if (scope?.Objects == null || expansion == null) return;

            // Nothing is folded: the fresh-level case. The MASK has to be whole, not a bool; there is no
            // early-out for an EMPTY mask, since roots have no parent and telling roots from the rest still
            // takes the walk.
            if (expansion.EffectiveMask == ObjectTypeMask.All && expansion.ExceptionCount == 0) return;

            foreach (var obj in scope.Objects.Values)
            {
                if (IsHidden(scope, obj.ObjectId, expansion)) into.Add(obj.ObjectId);
            }
        }

        // One place resolves a row's kind for three surfaces (fold glyph, fold tint, double-click), each of
        // which holds an id only while the base answer is per kind.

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
                // Resolved, not taken at face value: an unset parent, camera, local player and a dangling id
                // are legal values and no row here. A template's ROOT is one, hence TryGetObject (a field,
                // invisible to Objects).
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