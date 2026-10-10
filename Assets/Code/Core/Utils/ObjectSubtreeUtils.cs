using System;
using System.Collections.Generic;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;

namespace BH.Core.Utils
{
    // Copy/paste counterpart of PrefabMaterializer, kept apart: that one owns a placement's identity, this
    // copies an arbitrary selection. They share Copy -> mint id -> remap parents -> shift EVERY span, so read
    // MaterializePlacement/RemapParents with this. Free of LevelState/Unity; OpLevelPasteObjects writes it.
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
            => Collect(scope, roots, includeMaterialized: false);

        /// <summary>
        /// <see cref="Collect(IObjectScope,IEnumerable{ObjectId})"/>, with a say over whether a placement's
        /// materialized children come along. A pack needs them: <see cref="PrefabPackUtils.Collect"/>.
        /// </summary>
        public static Dictionary<ObjectId, RectObject> Collect(IObjectScope scope, IEnumerable<ObjectId> roots,
            bool includeMaterialized)
            => Collect(scope, roots, includeMaterialized, keepRootParents: false);

        // A duplicate keeps a root's parent reference where a paste drops it: a paste must survive landing
        // anywhere, a duplicate is the object beside itself. Materialize checks it still resolves.

        /// <summary>
        /// <see cref="Collect(IObjectScope,IEnumerable{ObjectId})"/>, keeping each root's own
        /// <see cref="RectObject.ParentObjectId"/> instead of dropping it - what a duplicate needs.
        /// </summary>
        public static Dictionary<ObjectId, RectObject> CollectKeepingParents(IObjectScope scope,
            IEnumerable<ObjectId> roots)
            => Collect(scope, roots, includeMaterialized: false, keepRootParents: true);

        private static Dictionary<ObjectId, RectObject> Collect(IObjectScope scope, IEnumerable<ObjectId> roots,
            bool includeMaterialized, bool keepRootParents)
        {
            var result = new Dictionary<ObjectId, RectObject>();
            if (scope?.Objects == null) return result;

            var childrenByParent = BuildChildrenIndex(scope);
            var materialized = includeMaterialized ? null : BuildMaterializedIndex(scope);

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
                    // Materialized children are rebuilt by the paste; carrying them would double them. A pack
                    // is the case that needs them, with no index to consult.
                    if (materialized != null && materialized.Contains(childId)) continue;
                    pending.Enqueue((childId, depth + 1));
                }
            }

            if (!keepRootParents)
            {
                foreach (var obj in result.Values)
                {
                    if (result.ContainsKey(obj.ParentObjectId)) continue;
                    if (IsReservedParent(obj.ParentObjectId)) continue;
                    obj.ParentObjectId = ObjectId.Null;
                }
            }

            return result;
        }

        // Camera and LocalPlayer survive a paste: fixed addresses, not ids a scope mints, so "does it still
        // resolve" has one answer everywhere. PrefabRoot does NOT ("the template I am inside"): Materialize
        // stops it crossing (ResolveRootParent), RuleParentObjectIdValid rejects it at level scope.

        /// <summary> Whether this parent is a fixed runtime address rather than an id some
        /// scope minted - the only kind a paste carries over. </summary>
        private static bool IsReservedParent(ObjectId parentId)
            => parentId == ObjectId.Camera || parentId == ObjectId.LocalPlayer;

        /// <summary>
        /// Writes a fresh, permanently-id'd copy of <paramref name="source"/> into
        /// <paramref name="host"/>, shifting the copy so its earliest object starts at
        /// <paramref name="targetFrame"/> and moving every root onto free layers, counting
        /// <paramref name="ignoredLayerOwners"/>' lanes as free.
        /// Appends what it created to <paramref name="created"/>.
        /// </summary>
        public static void Materialize(IReadOnlyDictionary<ObjectId, RectObject> source, IObjectScope host,
            IObjectIdCounter counter, int targetFrame, ObjectId parentId, List<RectObject> created,
            ICollection<ObjectId> ignoredLayerOwners = null)
        {
            if (source == null || source.Count == 0) return;

            var frameOffset = targetFrame - GetMinStartFrame(source);

            // The spans asked about are where the COPIES land: an empty stretch keeps the authored layers.
            // See LayerMath on why a layer is taken only where something is on it.
            var layerOffset = LayerMath.FindFreeLayerOffset(host,
                CollectRoots(source, host, parentId, frameOffset), ignoredLayerOwners);

            Materialize(source, host, counter, parentId, frameOffset, layerOffset, created);
        }

        // A paste lands where the author picked and must not bury what is there: it shifts in time and hunts
        // a free layer. A SPLIT keeps the frame and layer it has - its copy IS the second half.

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

                // The trailing "_<digits>" of a name is the object's own id, not part of what the
                // author called it - see NameIdSuffix. A copy carries a new id, so keeping the old
                // number would leave two objects claiming to be the same one.
                copy.Name = NameIdSuffix.Rewrite(copy.Name, copy.ObjectId.value);

                idRemap[pair.Key] = copy.ObjectId;
                copies.Add(copy);
            }

            for (var i = 0; i < copies.Count; i++)
            {
                var copy = copies[i];
                var isRoot = !idRemap.TryGetValue(copy.ParentObjectId, out var newParentId);

                copy.ParentObjectId = isRoot
                    ? ResolveRootParent(copy.ParentObjectId, host, parentId)
                    : newParentId;

                // The two offsets differ in kind: a LAYER is parent-relative (a child must not move), a SPAN
                // is absolute and a child is fitted against its parent's by number, so every copy shifts.
                // Else children stay behind and Frame2Id (resolved) / startFrame (authored) disagree.
                copy.Span = copy.Span.Shifted(frameOffset);

                // Clamped where the offset lands: RuleInRange is validation on demand, not a write guard.
                if (isRoot)
                    copy.Layer = Math.Clamp(copy.Layer + layerOffset,
                        ValueRules.MinLayer, ValueRules.MaxLayer);

                // A copied placement owns none of the original's materialized children; the caller refills.
                // Modifications are keyed by TEMPLATE-inner id and survive; so does PlacementOffset.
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
                // ROOTS ALONE: a child is contained in its parent, so it can only lower this by overhanging,
                // which is legal data that never plays. Folding one in would anchor the paste to nothing.
                if (source.ContainsKey(pair.Value.ParentObjectId)) continue;
                var start = pair.Value.Span.StartFrame;
                if (start < min) min = start;
            }

            return min == int.MaxValue ? 0 : min;
        }

        // A kept reference is honoured where it still means something: an ordinary id must resolve in the
        // HOST scope. Reserved parents are checked against the DESTINATION (RuleParentObjectIdValid):
        // Camera/LocalPlayer are unreachable inside a TEMPLATE, PrefabRoot is meaningless at level scope.

        /// <summary> The parent a root copy takes: its own kept one where that still resolves,
        /// <paramref name="fallbackId"/> otherwise. </summary>
        private static ObjectId ResolveRootParent(ObjectId keptId, IObjectScope host, ObjectId fallbackId)
        {
            if (!keptId.IsNotNull()) return fallbackId;
            if (keptId.IsValid()) return host.Objects.ContainsKey(keptId) ? keptId : fallbackId;
            if (!keptId.IsValidParent()) return fallbackId;

            var insideTemplate = host is Prefab;
            if (keptId == ObjectId.PrefabRoot) return insideTemplate ? keptId : fallbackId;

            return insideTemplate ? fallbackId : keptId;
        }

        // GLOBAL layers: a duplicate's roots keep their own parents; the offset stays shared. Roots alone,
        // as in GetMinStartFrame. Layer and span travel as one pair per root: one window over the whole
        // selection counted everything between two distant roots as occupied (LayerMath.FindFreeLayerOffset).

        /// <summary> Each root's effective layer paired with the span its copy will occupy. </summary>
        private static List<(int GlobalLayer, FrameSpan Span)> CollectRoots(
            IReadOnlyDictionary<ObjectId, RectObject> source, IObjectScope host, ObjectId parentId,
            int frameOffset)
        {
            var roots = new List<(int GlobalLayer, FrameSpan Span)>();
            foreach (var pair in source)
            {
                if (source.ContainsKey(pair.Value.ParentObjectId)) continue;

                var rootParentId = ResolveRootParent(pair.Value.ParentObjectId, host, parentId);
                roots.Add((LayerMath.GetGlobalLayer(rootParentId, host) + pair.Value.Layer,
                    pair.Value.Span.Shifted(frameOffset)));
            }

            return roots;
        }

        // The one caller that wants ids, not copies, is a DELETE: a parent deleted without children leaves
        // an ORPHAN in the file. A placement's materialized children are walked THROUGH but not returned
        // (DestroyPlacement removes them, and deleting twice throws); content parented under one comes back.

        /// <summary> Every id under <paramref name="roots"/>, the roots included, parents before
        /// children - so a caller undoing in reverse restores a parent before its child. </summary>
        public static void CollectIds(IObjectScope scope, IEnumerable<ObjectId> roots, List<ObjectId> into)
        {
            if (scope?.Objects == null || into == null) return;

            // roots and into may be the SAME list: roots is walked lazily while into is appended to, so the
            // aliased case enumerates a collection being modified. Snapshotting makes the signature honest.
            if (ReferenceEquals(roots, into)) roots = new List<ObjectId>(into);

            var childrenByParent = BuildChildrenIndex(scope);
            var materialized = BuildMaterializedIndex(scope);
            var seen = new HashSet<ObjectId>();
            var pending = new Queue<(ObjectId id, int depth)>();

            foreach (var rootId in roots)
            {
                if (!scope.Objects.ContainsKey(rootId) || !seen.Add(rootId)) continue;

                into.Add(rootId);
                pending.Enqueue((rootId, 0));
            }

            while (pending.Count > 0)
            {
                var (id, depth) = pending.Dequeue();

                // Bounded like every other walk over author data here - it can be cyclic.
                if (depth >= LevelRules.MaxObjectDepth) continue;
                if (!childrenByParent.TryGetValue(id, out var children)) continue;

                foreach (var childId in children)
                {
                    if (!seen.Add(childId)) continue;

                    if (!materialized.Contains(childId)) into.Add(childId);
                    pending.Enqueue((childId, depth + 1));
                }
            }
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