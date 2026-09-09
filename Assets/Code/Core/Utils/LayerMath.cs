using System.Collections.Generic;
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
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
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
            // A cycle IS validated (GraphRule.ParentCycle), but only where validation runs at all -
            // LevelLoaderService defaults LoadLevel to LevelValidation.Skip, so the game's own load
            // path never asks. Guard defensively rather than trusting the data is acyclic.
            var guard = scope.Objects.Count;

            while (scope.Objects.TryGetValue(parentId, out var parent))
            {
                layer += parent.Layer;
                parentId = parent.ParentObjectId;

                if (--guard < 0)
                {
                    BHLogger.LogWarning($"Cycle detected resolving effective Layer from {obj.ObjectId}", null,
                        nameof(LayerMath));
                    break;
                }
            }

            return layer;
        }

        // Lives here rather than on CreateObjectOperation (its original home, still its thinnest
        // caller) because a paste needs the same answer and cannot reach a protected static on an
        // operation base. Collision must be checked on the EFFECTIVE layer: two objects under
        // different parents can share the same local Layer without colliding, and can also collide
        // despite different local ones.

        /// <summary> Smallest LOCAL layer at or above <paramref name="startLayer"/> (relative to
        /// <paramref name="parentId"/>) whose effective layer no object in scope already occupies. </summary>
        public static int FindFirstFreeLayer(IObjectScope scope, int startLayer, ObjectId parentId)
        {
            var usedGlobalLayers = new HashSet<int>();
            foreach (var obj in scope.Objects.Values)
                usedGlobalLayers.Add(GetGlobalLayer(obj, scope));

            var parentGlobalLayer = GetGlobalLayer(parentId, scope);
            var globalLayer = parentGlobalLayer + startLayer;
            while (usedGlobalLayers.Contains(globalLayer)) globalLayer++;
            return globalLayer - parentGlobalLayer;
        }

        // The multi-object counterpart of FindFirstFreeLayer, and deliberately not a loop over it:
        // pasting N objects one at a time would let each one settle into the nearest hole, which
        // collapses the spacing the author gave them. One shared offset moves the whole set and
        // keeps their relative order AND their gaps, exactly like the paste's single frame offset
        // does for time. Bounded by MaxLayer, since a level dense enough to have no room at all
        // must land somewhere rather than spin.

        /// <summary> Smallest offset that puts every one of <paramref name="localLayers"/> (relative to
        /// <paramref name="parentId"/>) on an effective layer no object in scope occupies. </summary>
        public static int FindFreeLayerOffset(IObjectScope scope, IReadOnlyCollection<int> localLayers,
            ObjectId parentId)
        {
            if (localLayers.Count == 0) return 0;

            var usedGlobalLayers = new HashSet<int>();
            foreach (var obj in scope.Objects.Values)
                usedGlobalLayers.Add(GetGlobalLayer(obj, scope));

            var parentGlobalLayer = GetGlobalLayer(parentId, scope);

            for (var offset = 0; offset <= ValueRules.MaxLayer; offset++)
            {
                var free = true;
                foreach (var localLayer in localLayers)
                {
                    if (!usedGlobalLayers.Contains(parentGlobalLayer + localLayer + offset)) continue;
                    free = false;
                    break;
                }

                if (free) return offset;
            }

            return 0;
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