using System.Collections.Generic;
using BH.Core.Services;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Base
{
    // Shared record/revert logic for turning a direct, level-scoped edit on a materialized Prefab
    // child into a per-instance override (Modification) on the owning placement - used by both
    // EditObjectOperation<,> (its 8 opted-in leaves) and OpLevelObjectMove (drag-to-move's Layer
    // field). A plain static class rather than living on LevelEditorOperation itself, so it can call
    // PrefabMaterializer.TryFindOwningPlacement directly without the CS0176 shadowing workaround
    // LevelEditorOperation's own inherited PrefabMaterializer property would otherwise require.
    internal static class ModificationRecorder
    {
        public static void Record(IObjectScope targetScope, Level level, ObjectId objectId, string path, object value,
            out PrefabObject placement, out ModificationKey key, out Modification previous)
        {
            placement = null;
            key = default;
            previous = null;
            // Editing a Prefab template directly (Prefab Mode) isn't a per-instance override.
            if (targetScope is Prefab) return;
            if (!PrefabMaterializer.TryFindOwningPlacement(level.Game, objectId, out placement))
            {
                placement = null;
                return;
            }
            if (!TryGetInnerId(placement, objectId, out var innerId))
            {
                placement = null;
                return;
            }

            key = new ModificationKey(innerId, path);
            previous = placement.Modifications.GetValueOrDefault(key);
            placement.Modifications[key] = new Modification(innerId, path, value);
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
