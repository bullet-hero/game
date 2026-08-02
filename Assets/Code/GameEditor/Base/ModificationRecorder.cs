using BH.Core.Services;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Base
{
    // Shared record/revert/query logic for turning a direct, level-scoped edit on a materialized
    // Prefab child into a per-instance override (Modification) on the owning placement - used by
    // EditObjectOperation<,>, KeyframeOperation<,,>/KeyframeValueOperation<,,>'s opted-in leaves,
    // a handful of direct LevelEditorOperations (OpLevelObjectMove/ColliderId/EffectId/Alignment),
    // and Services.GameEditor's OverrideToggle (read-only status query for the per-field UI
    // checkbox). A plain static class rather than living on LevelEditorOperation itself, so it can
    // call PrefabMaterializer.TryFindOwningPlacement directly without the CS0176 shadowing
    // workaround LevelEditorOperation's own inherited PrefabMaterializer property would otherwise
    // require, and so it's callable from Services.GameEditor's UI layer too (public, not internal).
    public static class ModificationRecorder
    {
        // Two separate scopes deliberately, mirroring TargetScope/level.Game everywhere else in
        // this system: guardScope is only ever checked for "is this a Prefab-Mode edit of the
        // template itself" (never searched); searchScope is what TryFindOwningPlacement actually
        // walks. ObjectId numbering is scope-relative (each IObjectScope mints its own ids from 1),
        // so searching the WRONG scope isn't just "finds nothing" - it risks a false-positive match
        // against an unrelated object that happens to share the same numeric id in that scope.
        public static bool TryFind(IObjectScope guardScope, IObjectScope searchScope, ObjectId objectId, string path,
            out PrefabObject placement, out ModificationKey key, out Modification modification)
        {
            placement = null;
            key = default;
            modification = null;
            // Editing a Prefab template directly (Prefab Mode) isn't a per-instance override.
            if (guardScope is Prefab) return false;
            if (!PrefabMaterializer.TryFindOwningPlacement(searchScope, objectId, out placement))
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

        public static void Record(IObjectScope targetScope, Level level, ObjectId objectId, string path, object value,
            out PrefabObject placement, out ModificationKey key, out Modification previous)
        {
            TryFind(targetScope, level.Game, objectId, path, out placement, out key, out previous);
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
