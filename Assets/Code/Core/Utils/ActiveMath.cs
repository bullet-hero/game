using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.Shared.Logging;

namespace BH.Core.Utils
{
    // The Active counterpart of LayerMath: RectObject.Active gates rendering AND collision and is
    // INHERITED down the hierarchy (RectTransform2D.Apply folds a parent's state into its children,
    // exactly as it sums their layers), so an object whose own checkbox is ticked can still be
    // wholly absent from the level because an ancestor's is not. That difference is invisible in
    // the inspector - the Active toggle shows the object's OWN flag and nothing else - which is why
    // the brief line says it instead.
    //
    // Two questions, deliberately kept apart: IsActiveSelf is the authored flag, IsActiveInHierarchy
    // is what the level does with it, and only the second walks anything.
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public static class ActiveMath
    {
        /// <summary> False when <paramref name="obj"/> itself, or any ancestor of it, is inactive. </summary>
        public static bool IsActiveInHierarchy(RectObject obj, IObjectScope scope)
            => obj.Active && IsAncestryActive(obj, scope);

        /// <summary> False when some ANCESTOR of <paramref name="obj"/> is inactive - i.e. the object
        /// is hidden by something the inspector's own Active toggle does not show. </summary>
        public static bool IsAncestryActive(RectObject obj, IObjectScope scope)
        {
            if (scope?.Objects == null) return true;

            var parentId = obj.ParentObjectId;
            // A cycle IS validated (GraphRule.ParentCycle), but only where validation runs - the
            // game's own load path skips it - so this is bounded by the object count rather than
            // trusting the data is acyclic. The same guard LayerMath takes.
            var guard = scope.Objects.Count;

            while (scope.Objects.TryGetValue(parentId, out var parent))
            {
                if (!parent.Active) return false;
                parentId = parent.ParentObjectId;

                if (--guard < 0)
                {
                    BHLogger.LogWarning($"Cycle detected resolving effective Active from {obj.ObjectId}",
                        null, nameof(ActiveMath));
                    break;
                }
            }

            return true;
        }

        /// <summary> Convenience overload for a caller holding only an id; an unresolved one reads as
        /// active, the same way an unresolved id contributes 0 to <see cref="LayerMath"/>. </summary>
        public static bool IsActiveInHierarchy(ObjectId objectId, IObjectScope scope)
            => scope?.Objects == null || !scope.Objects.TryGetValue(objectId, out var obj)
                                      || IsActiveInHierarchy(obj, scope);
    }
}