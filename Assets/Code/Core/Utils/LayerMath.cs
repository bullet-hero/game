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

        // AN IGNORED OBJECT'S LANE COUNTS AS FREE, and the two callers that pass a set are the
        // author's own gestures at the timeline - a create and a paste (a duplicate through the
        // same paste). A subtree the author has FOLDED away is not on screen, so a lane it
        // occupies looks empty, and putting the new object above it drops it somewhere the author
        // was not pointing at - a folded prefab of thirty objects pushed every new object thirty
        // lanes down into blank space. Overlapping hidden content is legal authored data and is
        // the trade the fold already makes (a fold REMOVES rows and never moves one), so the lane
        // that looks free is the lane taken.
        //
        // A SPLIT still answers about the whole scope, and passes nothing: it is not a gesture
        // aimed at a lane at all. The second half IS the object it was cut from, so it keeps that
        // object's layer (MaterializePreserving) and never runs a search of any kind.
        //
        // Null therefore means "nothing is ignored", which is what a caller with no view of the
        // timeline passes - a generator run, an import, a test.

        /// <summary> Smallest LOCAL layer at or above <paramref name="startLayer"/> (relative to
        /// <paramref name="parentId"/>) whose effective layer nothing alive over
        /// <paramref name="window"/> already occupies, ignoring <paramref name="ignored"/>. </summary>
        public static int FindFirstFreeLayer(IObjectScope scope, int startLayer, ObjectId parentId,
            FrameSpan window, ICollection<ObjectId> ignored = null)
        {
            var occupancy = CollectOccupancy(scope, ignored);

            var parentGlobalLayer = GetGlobalLayer(parentId, scope);
            var globalLayer = parentGlobalLayer + startLayer;

            // Bounded by the level's own content rather than by MaxLayer: every layer above the
            // highest occupied one is free by construction, so there is nothing left to test.
            while (globalLayer <= occupancy.MaxLayer && !occupancy.IsFree(globalLayer, window))
                globalLayer++;

            return globalLayer - parentGlobalLayer;
        }

        // The multi-object counterpart of FindFirstFreeLayer, and deliberately not a loop over it:
        // pasting N objects one at a time would let each one settle into the nearest hole, which
        // collapses the spacing the author gave them. One shared offset moves the whole set and
        // keeps their relative order AND their gaps, exactly like the paste's single frame offset
        // does for time.
        //
        // EACH ROOT CARRIES ITS OWN SPAN, and that is what replaced a single window spanning the
        // whole selection. Two roots copied from opposite ends of a level opened a window covering
        // everything between them, so content neither of them shares a frame with counted as
        // occupied and the offset climbed for no reason. A root is blocked by what overlaps IT.

        /// <summary> Smallest offset that puts every one of <paramref name="roots"/> - each a
        /// parent-chain-summed layer paired with the span it will occupy - on an effective layer
        /// nothing overlapping that span holds, ignoring <paramref name="ignored"/>. </summary>
        public static int FindFreeLayerOffset(IObjectScope scope,
            IReadOnlyList<(int GlobalLayer, FrameSpan Span)> roots, ICollection<ObjectId> ignored = null)
        {
            if (roots == null || roots.Count == 0) return 0;

            var occupancy = CollectOccupancy(scope, ignored);

            var minGlobalLayer = int.MaxValue;
            var maxGlobalLayer = int.MinValue;
            for (var i = 0; i < roots.Count; i++)
            {
                if (roots[i].GlobalLayer < minGlobalLayer) minGlobalLayer = roots[i].GlobalLayer;
                if (roots[i].GlobalLayer > maxGlobalLayer) maxGlobalLayer = roots[i].GlobalLayer;
            }

            // The set moves as one block, so the search ends as soon as its LOWEST root clears the
            // highest occupied layer - everything above that is free, whatever the spans say. That
            // is the bound MaxLayer used to serve, and it is the level's own content instead of a
            // constant: a dense level no longer walks a thousand offsets to answer.
            var lastOffset = occupancy.MaxLayer - minGlobalLayer + 1;

            var offset = 0;
            while (offset < lastOffset)
            {
                var blocked = false;
                for (var i = 0; i < roots.Count; i++)
                {
                    if (occupancy.IsFree(roots[i].GlobalLayer + offset, roots[i].Span)) continue;

                    // Past the whole run blocking THIS root before re-testing the set: a run of
                    // occupied lanes is the ordinary shape of a level, and stepping one at a time
                    // would re-walk every earlier root for each lane of it.
                    do offset++;
                    while (offset < lastOffset
                           && !occupancy.IsFree(roots[i].GlobalLayer + offset, roots[i].Span));

                    blocked = true;
                    break;
                }

                if (!blocked) break;
            }

            // A level with no draw order left cannot be given more, so the highest root sits ON the
            // ceiling and the set overlaps what is there. That is a content limit rather than a
            // search failure, and it is the one case this method knowingly returns an occupied lane.
            // Checked on EVERY answer, not just the exhausted one: a selection spread across many
            // lanes reaches the ceiling with its top root while its bottom one still has room.
            if (maxGlobalLayer + offset > ValueRules.MaxLayer)
                offset = ValueRules.MaxLayer - maxGlobalLayer;

            return offset < 0 ? 0 : offset;
        }

        // A LAYER IS ONLY TAKEN WHERE AND WHEN SOMETHING IS ON IT. The searches above used to walk
        // every object in the scope, so a level whose highest layer was 11 put a new object on 12 -
        // even with the playhead parked on a frame where nothing plays at all, and even though 0 was
        // free there. Draw order is a per-frame question, and answering it against the whole
        // timeline made the number grow forever as a level was authored.
        //
        // The span stored is the RESOLVED one, matching what the level timeline draws and what the
        // object actually plays as: an object clipped away by its parent occupies no frame and
        // therefore no layer. Built whole rather than filtered by a window, because a paste asks
        // one question per root and no single window covers them. Per call - these run on an
        // author's gesture, not per frame.

        /// <summary> What each effective layer is occupied over, minus whatever
        /// <paramref name="ignored"/> names. </summary>
        private static LayerOccupancy CollectOccupancy(IObjectScope scope, ICollection<ObjectId> ignored)
        {
            var occupancy = new LayerOccupancy();
            if (scope?.Objects == null) return occupancy;

            // A TEMPLATE'S ROOT OCCUPIES A LANE LIKE ANY OTHER OBJECT, and it is a FIELD rather than
            // an entry in Objects (see Prefab.Root), so a sweep of the dictionary alone reported its
            // lane as free - and every object created inside a template landed on top of the root's
            // own row, which is what the Prefab timeline draws at that lane.
            if (scope is Prefab prefab && prefab.Root != null)
                occupancy.Add(prefab.Root.Layer, prefab.Root.Span);

            var resolveCache = new Dictionary<ObjectId, FrameSpan>(scope.Objects.Count);
            foreach (var pair in scope.Objects)
            {
                if (ignored != null && ignored.Contains(pair.Key)) continue;
                if (!FrameSpanFitMath.TryResolve(scope, pair.Key, resolveCache, out var played)) continue;

                occupancy.Add(GetGlobalLayer(pair.Value, scope), played);
            }

            return occupancy;
        }

        // One list per OCCUPIED layer rather than a set of layer numbers, which is what makes the
        // per-root question askable at all: "is lane L free over THIS span" instead of "is lane L
        // touched anywhere". The lists stay short - they hold the objects sharing one effective
        // layer - so a linear overlap scan beats sorting them, and nothing here outlives the call.
        private sealed class LayerOccupancy
        {
            private readonly Dictionary<int, List<FrameSpan>> _spans = new();

            /// <summary> Highest occupied layer; everything above it is free by construction.
            /// MinLayer - 1 while nothing is occupied at all, so every search ends immediately. </summary>
            public int MaxLayer { get; private set; } = ValueRules.MinLayer - 1;

            public void Add(int layer, FrameSpan span)
            {
                if (!_spans.TryGetValue(layer, out var list))
                {
                    list = new List<FrameSpan>();
                    _spans[layer] = list;
                }

                list.Add(span);
                if (layer > MaxLayer) MaxLayer = layer;
            }

            public bool IsFree(int layer, FrameSpan window)
            {
                if (!_spans.TryGetValue(layer, out var list)) return true;

                for (var i = 0; i < list.Count; i++)
                {
                    if (Overlaps(list[i], window)) return false;
                }

                return true;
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