using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Utils;

namespace BH.GameEditor.Base
{
    // Shared record/revert/query logic for turning a direct edit on a materialized Prefab child -
    // OR on a placement's own template-owned half - into a per-instance override (Modification) on
    // the placement that owns it. Used by
    // EditObjectOperation<,>, KeyframeOperation<,,>/KeyframeValueOperation<,,>'s opted-in leaves,
    // a handful of direct LevelEditorOperations (OpLevelObjectMove/ShapeId/EffectId/Alignment/
    // Parent), and Services.GameEditor's OverrideToggle/LocalTimelineView (read-only status
    // queries). A plain static class rather than living on LevelEditorOperation itself, so it can
    // call PrefabMaterializer.TryFindOwningPlacement directly without the CS0176 shadowing
    // workaround LevelEditorOperation's own inherited PrefabMaterializer property would otherwise
    // require, and so it's callable from Services.GameEditor's UI layer too (public, not internal).
    //
    // Deliberately scope-agnostic: `scope` is searched as-is, whether that's level.Game (editing a
    // materialized child directly, outside Prefab Mode) or a Prefab's own template (editing one of
    // ITS OWN nested placements' already-flattened children, while inside Prefab Mode for that
    // template - see PrefabMaterializer's own doc comment on nested placements). There is no
    // separate "is this a Prefab Mode edit" guard: TryFindOwningPlacement(scope, ...) already
    // returns false on its own whenever objectId is scope's own natively-authored content (not
    // materialized from anywhere within scope), which is exactly the case that must record no
    // override - so a blanket "scope is a Prefab -> never record" check would only ever discard a
    // result TryFindOwningPlacement was already correctly going to withhold, while ALSO wrongly
    // blocking the legitimate nested-placement case. ObjectId numbering is scope-relative (each
    // IObjectScope mints its own ids from 1), so callers must pass the SAME scope an edit's
    // TargetScope actually pinned (TargetScope ?? level.Game) - searching the wrong one isn't just
    // "finds nothing", it risks a false-positive match against an unrelated object that happens to
    // share the same numeric id in that other scope.
    public static class ModificationRecorder
    {
        public static bool TryFind(IObjectScope scope, ObjectId objectId, int field,
            out PrefabObject placement, out ModificationKey key, out Modification modification) =>
            TryFind(scope, objectId, field, null, out placement, out key, out modification);

        /// <summary> As <see cref="TryFind(IObjectScope, ObjectId, int, out PrefabObject, out ModificationKey, out Modification)"/>,
        /// answering the owner lookup from <paramref name="owners"/> - a read-only UI pass only; an
        /// operation never passes one, since it mutates the scope the index describes. </summary>
        public static bool TryFind(IObjectScope scope, ObjectId objectId, int field, PlacementOwnerIndex owners,
            out PrefabObject placement, out ModificationKey key, out Modification modification)
        {
            key = default;
            modification = null;

            if (!TryResolveTarget(scope, objectId, field, owners, out placement, out var innerId))
            {
                placement = null;
                return false;
            }

            key = new ModificationKey(innerId, field);
            return placement.Modifications.TryGetValue(key, out modification);
        }

        public static void Record(IObjectScope scope, ObjectId objectId, int field, object value,
            out PrefabObject placement, out ModificationKey key, out Modification previous)
        {
            TryFind(scope, objectId, field, out placement, out key, out previous);
            if (placement == null) return;

            placement.Modifications[key] = new Modification(key, value);
        }

        public static void Revert(PrefabObject placement, ModificationKey key, Modification previous)
        {
            if (placement == null) return;

            if (previous != null) placement.Modifications[key] = previous;
            else placement.Modifications.Remove(key);
        }

        // TWO WAYS AN EDIT BECOMES AN OVERRIDE, and the order between them is not interchangeable.
        //
        // 1. The edited object is a materialized CHILD of some placement in this scope. Its owner is
        //    the placement that minted it, and the key names it by its template-inner id. This is
        //    checked FIRST because a materialized copy of a NESTED placement satisfies both cases at
        //    once - it is a PrefabObject of its own AND something an outer placement owns - and the
        //    outer one is right: an override applies only within the prefab scope it lives in, and
        //    the next outer resync is what would otherwise throw the edit away.
        //
        // 2. The edited object IS a placement, and the field is one the TEMPLATE owns. Since
        //    Prefab.Root exists, a placement's Name and positional tracks are written from the
        //    template on every materialize and every resync (PrefabRootUtils.ApplyRoot) - so
        //    dragging a placement, scaling it or keyframing it has to record an override or the very
        //    next resync puts it back. That is not an added feature, it is what keeps a placement
        //    movable at all. The key names the root by its own id, ObjectId.PrefabRoot.
        //
        //    NARROWED TO THE TEMPLATE-OWNED FIELDS on purpose (ModificationFields.IsPrefabRootField).
        //    Span, Active and Layer stay the placement's own authored fields, nothing copies them off
        //    the root, and an override on one of them would be a second way to say what the author
        //    already said directly - one that additionally won, ApplyModifications running last. So
        //    OpLevelObjectMove, which moves span and layer together, records nothing here.
        //
        //    An EMPTY placement (PrefabId Null) has no template and therefore no root to diverge
        //    from; its own fields are simply its own.
        private static bool TryResolveTarget(IObjectScope scope, ObjectId objectId, int field,
            PlacementOwnerIndex owners, out PrefabObject placement, out ObjectId innerId)
        {
            innerId = ObjectId.Null;

            if (PrefabMaterializer.TryFindOwningPlacement(scope, objectId, owners, out placement))
                return PrefabRootUtils.TryGetInnerId(placement, objectId, out innerId);

            placement = null;
            if (!ModificationFields.IsPrefabRootField(field)) return false;
            if (scope == null || !scope.TryGetObject(objectId, out var obj)) return false;
            if (obj is not PrefabObject own || !own.PrefabId.IsEnabled()) return false;

            placement = own;
            innerId = ObjectId.PrefabRoot;
            return true;
        }

    }
}
