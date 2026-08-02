using BH.Core.Services;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Base
{
    // Shared record/revert/query logic for turning a direct edit on a materialized Prefab child
    // into a per-instance override (Modification) on the owning placement - used by
    // EditObjectOperation<,>, KeyframeOperation<,,>/KeyframeValueOperation<,,>'s opted-in leaves,
    // a handful of direct LevelEditorOperations (OpLevelObjectMove/ColliderId/EffectId/Alignment/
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
        public static bool TryFind(IObjectScope scope, ObjectId objectId, string path,
            out PrefabObject placement, out ModificationKey key, out Modification modification)
        {
            placement = null;
            key = default;
            modification = null;
            if (!PrefabMaterializer.TryFindOwningPlacement(scope, objectId, out placement))
            {
                placement = null;
                return false;
            }
            if (!TryGetInnerId(placement, objectId, out var innerId))
            {
                placement = null;
                return false;
            }

            key = new ModificationKey(innerId, path);
            return placement.Modifications.TryGetValue(key, out modification);
        }

        public static void Record(IObjectScope scope, ObjectId objectId, string path, object value,
            out PrefabObject placement, out ModificationKey key, out Modification previous)
        {
            TryFind(scope, objectId, path, out placement, out key, out previous);
            if (placement == null) return;

            placement.Modifications[key] = new Modification(key, value);
        }

        public static void Revert(PrefabObject placement, ModificationKey key, Modification previous)
        {
            if (placement == null) return;

            if (previous != null) placement.Modifications[key] = previous;
            else placement.Modifications.Remove(key);
        }

        private static bool TryGetInnerId(PrefabObject placement, ObjectId outerId, out ObjectId innerId)
        {
            foreach (var pair in placement.ObjectIds)
            {
                if (pair.Value != outerId) continue;
                innerId = pair.Key;
                return true;
            }
            innerId = ObjectId.Null;
            return false;
        }
    }
}
