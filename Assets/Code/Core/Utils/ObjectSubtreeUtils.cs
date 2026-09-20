using System;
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
    // operation - Copy, mint a fresh id, remap parents through an old->new table, shift EVERY
    // copy's span - and that shape is load-bearing in both, so read MaterializePlacement/
    // RemapParents alongside this file if either changes.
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
            => Collect(scope, roots, includeMaterialized: false);

        /// <summary>
        /// <see cref="Collect(IObjectScope,IEnumerable{ObjectId})"/>, with a say over the one thing
        /// a copy and a pack disagree about: whether a placement's materialized children come
        /// along. See <see cref="PrefabPackUtils.Collect"/> for why packing needs them.
        /// </summary>
        public static Dictionary<ObjectId, RectObject> Collect(IObjectScope scope, IEnumerable<ObjectId> roots,
            bool includeMaterialized)
            => Collect(scope, roots, includeMaterialized, keepRootParents: false);

        // A DUPLICATE and a PASTE want opposite things from a root's parent reference, which is why
        // this is a second entry point rather than an argument on the one above. A paste has to
        // survive landing anywhere - another scope, a template, a level whose ids mean nothing here -
        // so it drops the reference and lands at the top level. A duplicate is the same object beside
        // itself: dropping it tears the copy out of the hierarchy the author is looking at, and the
        // copy then reads a different transform, layer and lifetime than the thing it was copied
        // from. Materialize is what checks the kept id still resolves where the copy is going.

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
                    // A placement's materialized children are rebuilt from the template by the
                    // paste itself; carrying them along as ordinary objects would double every one
                    // of them the moment the copied placement re-materializes. A pack is the case
                    // where they must come along instead, and there is no index to consult at all.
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

        // A RESERVED PARENT SURVIVES A PASTE, and it is the one reference a paste keeps. Camera
        // and LocalPlayer are not ids a scope mints - they are fixed addresses of runtime
        // objects every level has - so "does this still resolve where the copy is going" has the
        // same answer everywhere and the reason a paste drops an ordinary parent does not apply.
        // Copying an object parented to the camera and pasting it beside itself used to hand
        // back an object at the top level, which reads a different transform and a different
        // effective layer than the thing it was copied from.
        //
        // PrefabRoot is deliberately NOT one of them here. It is a reserved address too, but it
        // means "the template I am inside", which a copy leaving that template is not - and
        // RuleParentObjectIdValid rejects it at level scope outright. Materialize is what stops
        // it crossing (ResolveRootParent), and this is the half that never offers it.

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

            // The spans asked about are where the COPIES land, not where the originals sit - a paste
            // onto an empty stretch of timeline collides with nothing and keeps the layers it was
            // authored with. See LayerMath's own note on why a layer is only taken where something
            // is on it, and on why each root answers for its own span rather than one shared window.
            var layerOffset = LayerMath.FindFreeLayerOffset(host,
                CollectRoots(source, host, parentId, frameOffset), ignoredLayerOwners);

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

                // THE TWO OFFSETS ARE NOT THE SAME KIND OF THING, and treating them as one is what
                // this used to get wrong. A LAYER is parent-relative, so moving a root moves its
                // whole subtree in draw order and a child must not be touched. A SPAN is not: a
                // child's start is a frame on the same timeline as its parent's - which is exactly
                // what FrameSpanFitMath clamps one against the other, by numeric comparison - so a
                // root that moves and a child that stays are no longer the same object in time.
                //
                // What that cost: pasting a subtree anywhere but its own frame left every child
                // behind, outside the parent it is fitted against, and LevelState's two halves then
                // disagreed - Ids.Frame2Id takes the RESOLVED span while RectInstance.startFrame
                // stays AUTHORED. A child with no anchor simply never played (TryResolve refuses a
                // span sharing no frame with its parent's); an ANCHORED one was clipped back onto
                // the parent's edge and drawn on frames before its own start, which is the
                // "Frame must be at least 1" assertion out of BuildInstancesJob.
                copy.Span = copy.Span.Shifted(frameOffset);

                // Clamped where the offset lands rather than trusted: Layer carries a RuleInRange,
                // which is validation run on demand and not a write-time guard, so a copy pushed
                // past the ceiling used to be authored out of range and reported much later by the
                // analyzer. The hunt already refuses to exceed it - this is the second writer.
                if (isRoot)
                    copy.Layer = Math.Clamp(copy.Layer + layerOffset,
                        ValueRules.MinLayer, ValueRules.MaxLayer);

                // A copied placement owns none of the originals' materialized children - the caller
                // re-materializes it, which is what refills this map. Modifications survive: they
                // are keyed by TEMPLATE-inner id and stay meaningful across any re-materialization.
                // So does PlacementOffset, and for the plainer reason that it is the placement's own
                // authored field, like the span the line above just shifted.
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
                // ROOTS ALONE, and not because a child's span is relative - it is absolute like
                // every other one. A child is CONTAINED in its parent, so it can only lower this
                // number by overhanging its own parent, which is legal authored data that never
                // plays. Folding one in would anchor the whole paste to a frame nothing is drawn on.
                if (source.ContainsKey(pair.Value.ParentObjectId)) continue;
                var start = pair.Value.Span.StartFrame;
                if (start < min) min = start;
            }

            return min == int.MaxValue ? 0 : min;
        }

        // A kept reference is honoured whenever it still means something where the copy is going.
        // An ordinary id has to still resolve, since a source collected against one scope may be
        // materialized into another (an imported clipboard, a paste into a template).
        //
        // THE RESERVED PARENTS ARE CHECKED AGAINST THE DESTINATION, not waved through. They never
        // appear in Objects, so a lookup answers nothing about them - but they are not all legal
        // everywhere, and RuleParentObjectIdValid is the rule this mirrors: Camera and LocalPlayer
        // are level-runtime objects an object inside a TEMPLATE cannot reach, and PrefabRoot means
        // "the template I am inside", which is meaningless at level scope. Passing either the
        // wrong way writes a parent the format rejects, from a gesture (a paste) that has no
        // business authoring one.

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

        // GLOBAL rather than local, because the roots of one set no longer share a parent: a
        // duplicate keeps each of them under the parent it was copied from. Resolving the sum here
        // is what lets the offset itself stay shared - see LayerMath.FindFreeLayerOffset.
        // Roots alone, for GetMinStartFrame's reason: a child rides its root's offset, and the
        // author's decision is that only the roots are asked about - a set dense enough to have its
        // children tested too would be pushed far up a dense level, which is the opposite of what
        // the hunt is for.
        //
        // THE LAYER AND THE SPAN TRAVEL TOGETHER, as one pair per root. They used to be collected
        // separately, the spans merged into one window covering the whole selection - so two roots
        // copied from opposite ends of a level made everything between them count as occupied.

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

        // A DELETE IS THE ONE CALLER THAT WANTS IDS AND NOT COPIES, and the walk is the same one
        // Collect does - which is why it lives here rather than beside the operation. Deleting a
        // parent and leaving its children behind writes an ORPHAN into the file: an object whose
        // ParentObjectId names nothing. Validation reports it, the runtime declines to draw it
        // (BuildInstancesJob clears an orphan's Active), and the hierarchy has no row to show it
        // under - so the author cannot even reach what they are being told about.
        //
        // A placement's MATERIALIZED children are walked THROUGH but not returned: destroying the
        // placement is what removes them (PrefabMaterializer.DestroyPlacement), and deleting one
        // twice would throw. Anything the author parented under one of them is ordinary content and
        // does come back, for the same reason the whole method exists.

        /// <summary> Every id under <paramref name="roots"/>, the roots included, parents before
        /// children - so a caller undoing in reverse restores a parent before its child. </summary>
        public static void CollectIds(IObjectScope scope, IEnumerable<ObjectId> roots, List<ObjectId> into)
        {
            if (scope?.Objects == null || into == null) return;

            // ROOTS AND INTO MAY BE THE SAME LIST, and a caller reusing one buffer for both is the
            // shape that reached here: roots is walked lazily while into is appended to, so the
            // aliased case either enumerates a collection being modified or - if the caller cleared
            // the buffer first, believing the two were separate - walks nothing and reports that the
            // selection held no objects. Snapshotting is one allocation on a path that already
            // builds two indexes, and it is what makes the signature honest.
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