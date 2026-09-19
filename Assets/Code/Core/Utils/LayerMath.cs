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

        // AN IGNORED OBJECT'S LANE COUNTS AS FREE, and the one caller that passes a set is the
        // timeline's own create: a subtree the author has FOLDED away is not on screen, so a
        // lane it occupies looks empty, and putting the new object above it drops it somewhere
        // the author was not pointing at - a folded prefab of thirty objects pushed every new
        // object thirty lanes down into blank space. Overlapping hidden content is legal
        // authored data and is the trade the fold already makes (a fold REMOVES rows and never
        // moves one), so the lane clicked on is the lane taken.
        //
        // Null is the ordinary case and means "nothing is ignored", which is what every other
        // caller passes - a paste, a duplicate and a split all answer about the whole scope.

        /// <summary> Smallest LOCAL layer at or above <paramref name="startLayer"/> (relative to
        /// <paramref name="parentId"/>) whose effective layer nothing alive over
        /// <paramref name="window"/> already occupies, ignoring <paramref name="ignored"/>. </summary>
        public static int FindFirstFreeLayer(IObjectScope scope, int startLayer, ObjectId parentId,
            FrameSpan window, ICollection<ObjectId> ignored = null)
        {
            var usedGlobalLayers = new HashSet<int>();
            CollectUsedGlobalLayers(scope, window, usedGlobalLayers, ignored);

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
        /// <paramref name="parentId"/>) on an effective layer nothing alive over
        /// <paramref name="window"/> occupies. </summary>
        public static int FindFreeLayerOffset(IObjectScope scope, IReadOnlyCollection<int> localLayers,
            ObjectId parentId, FrameSpan window)
        {
            if (localLayers.Count == 0) return 0;

            var parentGlobalLayer = GetGlobalLayer(parentId, scope);
            var globalLayers = new List<int>(localLayers.Count);
            foreach (var localLayer in localLayers) globalLayers.Add(parentGlobalLayer + localLayer);

            return FindFreeLayerOffset(scope, globalLayers, window);
        }

        // The form above assumes one parent for the whole set, which a DUPLICATE does not have: it
        // keeps each root under the parent it was copied from, and two roots under different parents
        // reach different effective layers from the same local one. Handing the sum over instead of
        // a parent lets the caller resolve that per root while the offset stays shared, which is the
        // whole point of the multi-object form.

        /// <summary> Smallest offset that puts every one of <paramref name="globalLayers"/> - already
        /// parent-chain-summed - on an effective layer nothing alive over <paramref name="window"/>
        /// occupies. </summary>
        public static int FindFreeLayerOffset(IObjectScope scope, IReadOnlyCollection<int> globalLayers,
            FrameSpan window)
        {
            if (globalLayers.Count == 0) return 0;

            var usedGlobalLayers = new HashSet<int>();
            CollectUsedGlobalLayers(scope, window, usedGlobalLayers, null);

            for (var offset = 0; offset <= ValueRules.MaxLayer; offset++)
            {
                var free = true;
                foreach (var globalLayer in globalLayers)
                {
                    if (!usedGlobalLayers.Contains(globalLayer + offset)) continue;
                    free = false;
                    break;
                }

                if (free) return offset;
            }

            return 0;
        }

        // A LAYER IS ONLY TAKEN WHERE AND WHEN SOMETHING IS ON IT. Both searches above used to walk
        // every object in the scope, so a level whose highest layer was 11 put a new object on 12 -
        // even with the playhead parked on a frame where nothing plays at all, and even though 0 was
        // free there. Draw order is a per-frame question, and answering it against the whole
        // timeline made the number grow forever as a level was authored.
        //
        // The span compared is the RESOLVED one, matching what the level timeline draws and what
        // the object actually plays as: an object clipped away by its parent occupies no frame and
        // therefore no layer. The cache is per call - these run on an author's gesture, not per
        // frame.

        /// <summary> Effective layers occupied by everything whose resolved span overlaps
        /// <paramref name="window"/>, minus whatever <paramref name="ignored"/> names. </summary>
        private static void CollectUsedGlobalLayers(IObjectScope scope, FrameSpan window,
            HashSet<int> used, ICollection<ObjectId> ignored)
        {
            if (scope?.Objects == null) return;

            // A TEMPLATE'S ROOT OCCUPIES A LANE LIKE ANY OTHER OBJECT, and it is a FIELD rather than
            // an entry in Objects (see Prefab.Root), so a sweep of the dictionary alone reported its
            // lane as free - and every object created inside a template landed on top of the root's
            // own row, which is what the Prefab timeline draws at that lane. Its span is the
            // template's whole timeline, so it is checked for overlap like everything else rather
            // than added unconditionally: a caller asking about a window is entitled to the same
            // answer here as anywhere.
            if (scope is Prefab prefab && prefab.Root != null && Overlaps(prefab.Root.Span, window))
                used.Add(prefab.Root.Layer);

            var resolveCache = new Dictionary<ObjectId, FrameSpan>(scope.Objects.Count);
            foreach (var pair in scope.Objects)
            {
                if (ignored != null && ignored.Contains(pair.Key)) continue;
                if (!FrameSpanFitMath.TryResolve(scope, pair.Key, resolveCache, out var played)) continue;
                if (!Overlaps(played, window)) continue;

                used.Add(GetGlobalLayer(pair.Value, scope));
            }
        }

        /// <summary> Whether two half-open spans share a frame. </summary>
        private static bool Overlaps(FrameSpan a, FrameSpan b) =>
            a.StartFrame < b.EndFrame && b.StartFrame < a.EndFrame;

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