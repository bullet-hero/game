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

        // Collision is checked on the EFFECTIVE layer: objects under different parents can share a local
        // Layer without colliding, and collide despite different local ones. Create and paste share this.

        // An ignored object's lane counts as FREE: the callers pass the FOLDED-away subtrees (create, paste,
        // duplicate); a split passes nothing, null = nothing ignored. Why: OBJECT_HIERARCHY.md (Docs).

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

        // Not a loop over FindFirstFreeLayer: one shared offset keeps the spacing the author gave the set.
        // Each root carries its OWN span - one window over the selection counted unrelated content as taken.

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

            // The lowest root clearing the highest occupied layer ends the search: above it all is free.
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

            // At the ceiling the highest root sits ON MaxLayer and overlaps: a content limit, not a failure.
            // Checked on every answer: a spread selection hits it with its top root, the bottom has room.
            if (maxGlobalLayer + offset > ValueRules.MaxLayer)
                offset = ValueRules.MaxLayer - maxGlobalLayer;

            return offset < 0 ? 0 : offset;
        }

        // A layer is taken only where and when something is on it: draw order is a per-frame question.
        // The span stored is the RESOLVED one (a clipped-away object takes no layer). Per call, on a gesture.

        /// <summary> What each effective layer is occupied over, minus whatever
        /// <paramref name="ignored"/> names. </summary>
        private static LayerOccupancy CollectOccupancy(IObjectScope scope, ICollection<ObjectId> ignored)
        {
            var occupancy = new LayerOccupancy();
            if (scope?.Objects == null) return occupancy;

            // A template's root takes a lane but is a FIELD (Prefab.Root), not in Objects: add it by hand.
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

        // One list per OCCUPIED layer, so "is lane L free over THIS span" is askable; a linear scan.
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

        // Runtime twin of the overloads above. Walks the MODEL chain (Id2ParentId), not the frame's parent
        // indexes: an ancestor not alive this frame still counts. Bounded by MaxObjectDepth (a partial sum
        // on overflow), not by the object count - a per-frame path does not count the level.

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