using System.Collections.Generic;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;

namespace BH.Core.Utils
{
    // The copy/paste counterpart of PrefabMaterializer, kept separate rather than folded into it:
    // that service copies a TEMPLATE into a placement and owns the placement's own bookkeeping
    // (ObjectIds, Modifications, resync, cycle checks), while this copies an arbitrary authored
    // selection with none of that identity attached. What the two DO share is the shape of the
    // operation - Copy, mint a fresh id, remap parents through an old->new table, shift the span -
    // and that shape is load-bearing in both, so read MaterializePlacement/RemapParents alongside
    // this file if either changes.
    //
    // Deliberately free of LevelState and every Unity type: the whole point is that both halves are
    // plain dictionary arithmetic that an EditMode test can drive directly. Writing the result into
    // LevelState, and re-materializing any PrefabObject placement among the copies, are the CALLER's
    // job (see GameEditor's OpLevelPasteObjects) - both need a Level and a ref LevelState this
    // layer has no business taking.
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public static class ObjectSubtreeUtils
    {
        /// <summary>
        /// Deep-copies <paramref name="roots"/> and everything parented under them into a
        /// standalone dictionary. Ids stay as authored (they are local to the copy from here on);
        /// an object whose parent did not come along becomes a root, its parent reference dropped.
        /// </summary>
        public static Dictionary<ObjectId, RectObject> Collect(IObjectScope scope, IEnumerable<ObjectId> roots)
        {
            var result = new Dictionary<ObjectId, RectObject>();
            if (scope?.Objects == null) return result;

            var childrenByParent = BuildChildrenIndex(scope);
            var materialized = BuildMaterializedIndex(scope);

            var pending = new Queue<(ObjectId id, int depth)>();
            foreach (var rootId in roots)
            {
                if (!scope.Objects.ContainsKey(rootId)) continue;
                pending.Enqueue((rootId, 0));
            }

            while (pending.Count > 0)
            {
                var (id, depth) = pending.Dequeue();
                if (result.ContainsKey(id)) continue;
                if (!scope.Objects.TryGetValue(id, out var obj)) continue;

                result.Add(id, obj.Copy());

                // Bounded like every other parent-chain walk in this layer - author data can be
                // cyclic, and BuildChildrenIndex faithfully reproduces a cycle as one.
                if (depth >= LevelRules.MaxObjectDepth) continue;
                if (!childrenByParent.TryGetValue(id, out var children)) continue;

                foreach (var childId in children)
                {
                    // A placement's materialized children are rebuilt from the template by the
                    // paste itself; carrying them along as ordinary objects would double every one
                    // of them the moment the copied placement re-materializes.
                    if (materialized.Contains(childId)) continue;
                    pending.Enqueue((childId, depth + 1));
                }
            }

            foreach (var obj in result.Values)
            {
                if (result.ContainsKey(obj.ParentObjectId)) continue;
                obj.ParentObjectId = ObjectId.Null;
            }

            return result;
        }

        /// <summary>
        /// Writes a fresh, permanently-id'd copy of <paramref name="source"/> into
        /// <paramref name="host"/>, shifting the copy so its earliest object starts at
        /// <paramref name="targetFrame"/> and moving every root onto free layers.
        /// Appends what it created to <paramref name="created"/>.
        /// </summary>
        public static void Materialize(IReadOnlyDictionary<ObjectId, RectObject> source, IObjectScope host,
            IObjectIdCounter counter, int targetFrame, ObjectId parentId, List<RectObject> created)
        {
            if (source == null || source.Count == 0) return;

            var frameOffset = targetFrame - GetMinStartFrame(source);
            var layerOffset = LayerMath.FindFreeLayerOffset(host, CollectRootLayers(source), parentId);

            Materialize(source, host, counter, parentId, frameOffset, layerOffset, created);
        }

        // A paste lands somewhere the author picked and must not bury what is already there, so it
        // shifts in time and hunts a free layer. A SPLIT is the opposite case: the copy IS the
        // second half of what it was cut from, so it has to keep the frame and the layer it already
        // has - offsetting either would move content the author never touched.

        /// <summary>
        /// Writes a fresh, permanently-id'd copy of <paramref name="source"/> into
        /// <paramref name="host"/> at exactly the frames and layers it already carries. Same mint /
        /// remap-parents / append-to-created contract as <see cref="Materialize"/>, without either
        /// offset.
        /// </summary>
        public static void MaterializePreserving(IReadOnlyDictionary<ObjectId, RectObject> source,
            IObjectScope host, IObjectIdCounter counter, ObjectId parentId, List<RectObject> created)
        {
            if (source == null || source.Count == 0) return;
            Materialize(source, host, counter, parentId, 0, 0, created);
        }

        private static void Materialize(IReadOnlyDictionary<ObjectId, RectObject> source, IObjectScope host,
            IObjectIdCounter counter, ObjectId parentId, int frameOffset, int layerOffset,
            List<RectObject> created)
        {
            var idRemap = new Dictionary<ObjectId, ObjectId>(source.Count);
            var copies = new List<RectObject>(source.Count);

            foreach (var pair in source)
            {
                var copy = pair.Value.Copy();
                copy.ObjectId = counter.GetNextObjectId();
                idRemap[pair.Key] = copy.ObjectId;
                copies.Add(copy);
            }

            for (var i = 0; i < copies.Count; i++)
            {
                var copy = copies[i];
                var isRoot = !idRemap.TryGetValue(copy.ParentObjectId, out var newParentId);

                // A child's span and layer are both relative to its parent, so only a root takes
                // the offsets - the same reason PrefabMaterializer.ApplyPlacementFrameOffset moves
                // a placement's start and nothing else.
                copy.ParentObjectId = isRoot ? parentId : newParentId;
                if (isRoot)
                {
                    copy.Span = copy.Span.Shifted(frameOffset);
                    copy.Layer += layerOffset;
                }

                // A copied placement owns none of the originals' materialized children - the caller
                // re-materializes it, which is what refills this map. Modifications survive: they
                // are keyed by TEMPLATE-inner id and stay meaningful across any re-materialization.
                if (copy is PrefabObject placement) placement.ObjectIds.Clear();

                host.Objects.Add(copy.ObjectId, copy);
                created.Add(copy);
            }
        }

        /// <summary> Earliest start frame in the set - the point a paste aligns onto its target frame. </summary>
        public static int GetMinStartFrame(IReadOnlyDictionary<ObjectId, RectObject> source)
        {
            var min = int.MaxValue;
            foreach (var pair in source)
            {
                // Roots alone: a child's span is authored against its parent's, so folding one in
                // would anchor the paste to a number the author never sees on the timeline.
                if (source.ContainsKey(pair.Value.ParentObjectId)) continue;
                var start = pair.Value.Span.StartFrame;
                if (start < min) min = start;
            }
            return min == int.MaxValue ? 0 : min;
        }

        private static List<int> CollectRootLayers(IReadOnlyDictionary<ObjectId, RectObject> source)
        {
            var layers = new List<int>();
            foreach (var pair in source)
            {
                if (source.ContainsKey(pair.Value.ParentObjectId)) continue;
                layers.Add(pair.Value.Layer);
            }
            return layers;
        }

        private static Dictionary<ObjectId, List<ObjectId>> BuildChildrenIndex(IObjectScope scope)
        {
            // The format stores parenthood on the child alone (there is no child list anywhere), so
            // walking DOWN needs this built first, every time.
            var index = new Dictionary<ObjectId, List<ObjectId>>();
            foreach (var pair in scope.Objects)
            {
                var parentId = pair.Value.ParentObjectId;
                if (!parentId.IsValid()) continue;

                if (!index.TryGetValue(parentId, out var children))
                {
                    children = new List<ObjectId>();
                    index[parentId] = children;
                }
                children.Add(pair.Key);
            }
            return index;
        }

        private static HashSet<ObjectId> BuildMaterializedIndex(IObjectScope scope)
        {
            var materialized = new HashSet<ObjectId>();
            foreach (var pair in scope.Objects)
            {
                if (pair.Value.GetModelType() != ObjectType.PrefabObject) continue;
                if (pair.Value is not PrefabObject placement) continue;

                foreach (var outerId in placement.ObjectIds.Values)
                    materialized.Add(outerId);
            }
            return materialized;
        }
    }
}
