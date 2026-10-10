using System.Collections.Generic;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Utils;

namespace BH.Services.GameEditor.Utils
{
    // Splitting a selection by object type is the Object tab's whole routing, out of InspectorView so
    // EditMode can test it. A heterogeneous selection keeps EVERY type's foldout: hiding them unless uniform
    // would remove the shape editors from the commonest mixed selection.

    public static class SelectionBuckets
    {
        /// <summary>
        /// Resolves ids against <paramref name="scope"/> and splits them per <see cref="ObjectType"/>.
        /// An id that no longer resolves is skipped, not reported - a raw canvas click resolves
        /// against what is RENDERED, which can legitimately not exist in the active scope.
        /// <see cref="ObjectId.PrefabRoot"/> resolves like any other id, through
        /// <see cref="ObjectScopeExtensions.TryGetObject"/>.
        /// </summary>
        public static void Split(IObjectScope scope, IReadOnlyList<ObjectId> ids,
            List<RectObject> all, Dictionary<ObjectType, List<RectObject>> byType)
        {
            all.Clear();
            foreach (var bucket in byType.Values) bucket.Clear();

            if (scope == null || ids == null) return;

            for (var i = 0; i < ids.Count; i++)
            {
                if (!scope.TryGetObject(ids[i], out var obj)) continue;

                all.Add(obj);

                // Read the type off the MODEL, never off LevelState.Instances.ObjectTypes - an
                // inner template object selected inside Prefab Mode has no LevelState entry at all.
                var type = obj.GetModelType();
                if (!byType.TryGetValue(type, out var bucket))
                {
                    bucket = new List<RectObject>();
                    byType[type] = bucket;
                }
                bucket.Add(obj);
            }
        }

        /// <summary> The bucket for one type, or an empty list - never null. </summary>
        public static List<T> Typed<T>(Dictionary<ObjectType, List<RectObject>> byType, ObjectType type,
            List<T> reuse) where T : RectObject
        {
            reuse.Clear();
            if (!byType.TryGetValue(type, out var bucket)) return reuse;

            for (var i = 0; i < bucket.Count; i++)
                if (bucket[i] is T typed) reuse.Add(typed);
            return reuse;
        }
    }
}
