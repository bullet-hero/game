using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Shared.Logging;
using Unity.Collections;

namespace BH.Core.Utils
{
    // Layer is local to an object's immediate parent everywhere (editor and runtime alike) - this
    // is the edit-time (RectObject/IObjectScope) equivalent of what RectTransform2D.Apply already
    // does for the runtime NativeArray<RectTransform2D> pipeline (layer += parent.layer).
    public static class LayerMath
    {
        // Looks up objectId itself first - lets callers holding only a ParentObjectId (which may be
        // Null/Camera/LocalPlayer/PrefabRoot/missing) skip pre-validating it themselves; an
        // unresolved id simply contributes 0.
        public static int GetGlobalLayer(ObjectId objectId, IObjectScope scope) =>
            scope.Objects.TryGetValue(objectId, out var obj) ? GetGlobalLayer(obj, scope) : 0;

        // Convenience overload for callers that already hold the RectObject (timeline rebuild
        // loops), and works for a not-yet-inserted candidate object.
        public static int GetGlobalLayer(RectObject obj, IObjectScope scope)
        {
            var layer = obj.Layer;
            var parentId = obj.ParentObjectId;
            // RuleParentObjectIdValid doesn't check for parent cycles yet (BulletHeroSDK/CLAUDE.md
            // TODO) - guard defensively instead of trusting the data is acyclic.
            var guard = scope.Objects.Count;

            while (scope.Objects.TryGetValue(parentId, out var parent))
            {
                layer += parent.Layer;
                parentId = parent.ParentObjectId;

                if (--guard < 0)
                {
                    BHLogger.LogWarning($"Cycle detected resolving effective Layer from {obj.ObjectId}", null, nameof(LayerMath));
                    break;
                }
            }

            return layer;
        }

        // The runtime twin of the two overloads above, walking LevelState's native maps instead of a
        // managed IObjectScope. Deliberately walks the MODEL chain (Id2ParentId), not the frame's
        // ParentFrameIndexes the way BuildInstancesParentingJob does: an ancestor that isn't alive
        // this frame still contributes its layer, so a value keyed by this can't change just because
        // a parent scrolled out of the frame.
        //
        // Bounded by MaxObjectDepth rather than by the object count - a per-frame path has no
        // business counting the level, and author data can be cyclic. Stopping early yields a
        // partial sum, which is the same bounded-and-wrong failure mode the parenting job takes.

        /// <summary> Effective (parent-chain-summed) layer of one object, from LevelState's own maps. </summary>
        public static float GetGlobalLayer(ObjectId objectId,
            in NativeHashMap<ObjectId, ObjectId> id2ParentId, in NativeHashMap<ObjectId, float> layers)
        {
            var layer = 0f;
            var id = objectId;

            for (var guard = 0; guard < LevelRules.MaxObjectDepth; guard++)
            {
                if (!layers.TryGetValue(id, out var ownLayer)) break;
                layer += ownLayer;

                if (!id2ParentId.TryGetValue(id, out var parentId)) break;
                if (!parentId.IsNotNull()) break;

                id = parentId;
            }

            return layer;
        }
    }
}
