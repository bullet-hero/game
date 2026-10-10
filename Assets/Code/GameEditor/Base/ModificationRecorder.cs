using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Utils;

namespace BH.GameEditor.Base
{
    // Record/revert/query of per-instance overrides (Modification) for an edit on a materialized Prefab child
    // or a placement's template-owned half. Scope-agnostic: pass the SAME scope the edit pinned (TargetScope
    // ?? level.Game), since ObjectId numbering is scope-relative. No "in Prefab Mode" guard (Base/CLAUDE.md).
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

        // Two ways an edit becomes an override, and the ORDER matters (Base/CLAUDE.md, "Per-instance prefab
        // overrides"): 1. a materialized CHILD of a placement in this scope, checked first; 2. a placement
        // and a template-owned field (ModificationFields.IsPrefabRootField), keyed by ObjectId.PrefabRoot.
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
