using System;
using System.Collections.Generic;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.SDK.Utils;

namespace BH.Core.Utils
{
    // The inverse of PrefabFlattenUtils: a selection of ordinary objects becomes a template, and the
    // placement its caller creates alongside re-materializes exactly what was there. Packing is
    // therefore defined by what MATERIALIZATION will do to the result - every rule below is the
    // mirror of one in PrefabMaterializer, and the two only stay correct together:
    //
    // - a template's spans are LOCAL to its own timeline, and ApplyPlacementFrameOffset adds the
    //   placement's start back onto EVERY copy, so packing subtracts it from every copy here and
    //   reports it to the caller - see the loop for what moving the roots alone did;
    // - a root's parent becomes PrefabRoot, which RemapParents resolves back to the placement;
    // - a LAYER is parent-relative, so only a root's is ever the pack's business - and a pack moves
    //   no layer at all, since the placement lands on the layer this reports back;
    // - the placement is created with an identity transform, so authored layers stay as they are and
    //   LayerMath.GetGlobalLayer sums to what it summed to before.
    //
    // A TEMPLATE OWNS ITS ROOT NOW, and that is what the promotion below spends: packing a single
    // plain group node used to yield placement -> that node -> its children, two grouping nodes in a
    // row with no operation anywhere that merges one into the other. The node BECOMES the root
    // instead, under its own name and with its own keys, which is why nothing disappears and why the
    // rule is one sentence: select one group node and it is the prefab's root, select anything else
    // and a new root is made. For a leaf - a shape, a text - the extra node is not redundant at all,
    // so this is an optimization of a degenerate case and not a mode.
    //
    // Deliberately free of Level, LevelState and every Unity type, exactly like ObjectSubtreeUtils
    // next to it: writing the template into Level.Resources and creating the placement are the
    // CALLER's job (see Services.GameEditor's PrefabPackService).
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public static class PrefabPackUtils
    {
        // The lowest layer a packed root may take inside the template. One rather than zero because
        // Prefab.Root occupies zero and a layer is parent-relative: a child on the same number as
        // its parent is drawn in the same band as the node it hangs off.
        private const int FirstContentLayer = 1;

        // A COPY DROPS A PLACEMENT'S MATERIALIZED CHILDREN AND A PACK KEEPS THEM, and that is the
        // one place the two disagree. A paste re-materializes the placement it copied, so carrying
        // the copies along would double every one of them; a template instead stores its nested
        // placements ALREADY materialized (Prefab.Objects' own comment), and PrefabMaterializer
        // .FindPlacements identifies such a copy precisely by its id appearing as a VALUE in the
        // owning placement's ObjectIds - so a template packed without them would hold a nested
        // placement owning nothing, and the next resync would mint a second set beside it.

        /// <summary> Every object one pack has to take: the selection's subtrees, including the
        /// materialized children of any placement among them. </summary>
        public static Dictionary<ObjectId, RectObject> Collect(IObjectScope scope, IEnumerable<ObjectId> roots)
            => ObjectSubtreeUtils.Collect(scope, roots, includeMaterialized: true);

        /// <summary>
        /// Builds the template a packed selection becomes: ids minted from the template's own
        /// counter, parents remapped, every span normalized onto its local timeline.
        /// <paramref name="startFrame"/> and <paramref name="layer"/> are what the placement must be
        /// created at for the level to look unchanged.
        /// </summary>
        public static Prefab Pack(PrefabId prefabId, string name,
            IReadOnlyDictionary<ObjectId, RectObject> source, out int startFrame, out int layer)
        {
            var prefab = new Prefab { PrefabId = prefabId };
            prefab.Root.Name = name;

            startFrame = FrameRules.MinFrame;
            layer = ValueRules.DefaultLayer;

            // NOTHING PACKED LEAVES THE MODEL'S OWN DEFAULT ALONE rather than clamping to one frame.
            // An empty template is not a template of length 1 - it is a template nothing has been
            // put in yet, and PrefabRules.DefaultFrameDuration is the timeline an author then gets
            // to author into.
            if (source == null || source.Count == 0) return prefab;

            startFrame = ObjectSubtreeUtils.GetMinStartFrame(source);

            // LAYERS ARE REBASED ONTO THE ROOT EXACTLY AS SPANS ARE REBASED ONTO ITS TIMELINE, and
            // they were not: every span moves onto the template's own timeline with startFrame
            // handed back for the placement to carry, while the packed roots kept the layers they
            // had in the level and the placement was left on ValueRules.DefaultLayer. The template
            // then described its content relative to nothing - Prefab.Root sits at layer zero, so a
            // node packed at layer 7 read as "seven above the root" when what the author meant was
            // "where it was". The draw order came out right either way, since an effective layer is
            // the sum of the chain and the placement contributed nothing to it, but every number
            // inside the template was the level's rather than the template's.
            //
            // The offset is the MINIMUM over the packed ROOTS, mirroring GetMinStartFrame: the
            // lowest of them lands on FirstContentLayer and the rest keep their distances. It
            // goes to the placement, which is parented to whatever the roots already agreed on
            // (OpLevelObjectPrefabPack.ResolveCommonParent), so placement.Layer plus the copy's is
            // the layer the object had - the draw order is preserved by construction, not by luck.
            //
            // AND IT LANDS ON FirstContentLayer, NOT ON ZERO. Zero is Prefab.Root's own layer, so
            // rebasing the lowest root onto it put a packed node exactly where the root sits - two
            // things in one slot, which reads as the first node BEING the root. One above it is the
            // first free layer, and every SUM is untouched (the placement takes one less in exchange),
            // so nothing moves on screen. Floored at ValueRules.MinLayer for the one selection that
            // already sits on it: there is no step below for the placement to take, and the content
            // keeps zero rather than the placement leaving the legal range.
            var layerBase = Math.Max(GetMinRootLayer(source) - FirstContentLayer, ValueRules.MinLayer);

            // The promoted node is deliberately left OUT of idRemap as well as out of Objects, which
            // is what makes the loop below see its children as roots and parent them to PrefabRoot -
            // the same branch an ordinary pack takes, reached for the opposite reason.
            var promotedId = FindPromotableRoot(source);

            var idRemap = new Dictionary<ObjectId, ObjectId>(source.Count);
            var copies = new List<RectObject>(source.Count);

            foreach (var pair in source)
            {
                if (pair.Key == promotedId) continue;

                var copy = pair.Value.Copy();
                copy.ObjectId = prefab.GetNextObjectId();
                idRemap[pair.Key] = copy.ObjectId;
                copies.Add(copy);
            }

            var lastFrame = FrameRules.NoFrame;

            if (promotedId.IsValid())
            {
                // ITS SPAN AND ITS LAYER GO TO THE PLACEMENT, its name and its tracks to the root -
                // the ownership table (PrefabRootUtils), applied at the one moment an instance is
                // pushed into a template. The span becomes the template's whole timeline, which is
                // what makes the promotion reversible: the node's own lifetime is not recomputed
                // from its children, so a group outliving what it holds keeps outliving it.
                // A PROMOTION NEEDS NO REBASE: the promoted node IS the root, so its own layer is
                // the offset (the root's is pinned at zero) and its children are already relative
                // to it. layerBase would be that same number - it is the only root there is.
                var promoted = source[promotedId];
                lastFrame = promoted.Span.Shifted(FrameRules.MinFrame - startFrame).LastFrame;
                layer = promoted.Layer;
                PromoteToRoot(prefab.Root, promoted);
            }

            for (var i = 0; i < copies.Count; i++)
            {
                var copy = copies[i];
                var isRoot = !idRemap.TryGetValue(copy.ParentObjectId, out var newParentId);

                // PrefabRoot rather than Null: the two are equivalent to the materializer, but only
                // one of them SAYS "attach to this prefab's root" (see ObjectId.PrefabRoot).
                copy.ParentObjectId = isRoot ? ObjectId.PrefabRoot : newParentId;

                // EVERY SPAN MOVES, ROOT OR NOT, and that is what makes a pack reversible. A span is
                // ABSOLUTE - a child's start is a frame on the same timeline as its parent's, not an
                // offset from it, which is exactly what FrameSpanFitMath clamps one against the
                // other - and PrefabMaterializer.ApplyPlacementFrameOffset puts the placement's
                // start back onto EVERY copy it writes, children included. Moving only the roots
                // therefore left every child of a selection packed at frame F sitting F - MinFrame
                // frames late, i.e. outside its own parent: LevelState's two halves then disagreed
                // by more than the object's whole lifetime (Ids.Frame2Id takes the RESOLVED span,
                // clipped back onto the parent's edge, while RectInstance.startFrame stays
                // AUTHORED), and BuildInstancesJob threw "Frame must be at least 1" on the first
                // frame it drew the object - taking the rest of its batch's ParentFrameIndexes down
                // with it, which is what the MaxChildInherit assertion downstream was reporting.
                //
                // Onto the template's OWN timeline, which starts at FrameRules.MinFrame like every
                // other one - not at zero, which is no longer a frame.
                copy.Span = copy.Span.Shifted(FrameRules.MinFrame - startFrame);

                // ONLY A ROOT MOVES, for the reason a layer is parent-relative at all: a child's
                // Layer is already a distance from its own parent, and shifting it would move the
                // child away from a parent that moved with it.
                if (isRoot && !promotedId.IsValid())
                {
                    copy.Layer -= layerBase;
                    layer = layerBase;
                }

                // AN ANCHOR SURVIVES A PROMOTION AND NOT AN ORDINARY PACK, and the asymmetry is
                // the whole of what an anchor means: "this edge follows the parent's". An ordinary
                // pack gives a root a parent the author never chose - the placement, in place of
                // whatever it hung off - so the flag would state an intent about something else. A
                // promotion changes nothing about which object a child hangs off: the node it was
                // parented to IS the root now, and the placement is that node.
                if (isRoot && !promotedId.IsValid())
                {
                    copy.Span = copy.Span.WithAnchors(FrameAnchor.None);
                    if (copy.Span.LastFrame > lastFrame) lastFrame = copy.Span.LastFrame;
                }

                if (copy is PrefabObject placement) RemapMaterializedIds(placement, idRemap);

                prefab.Objects.Add(copy.ObjectId, copy);
            }

            PrefabRootUtils.SetTemplateLength(prefab, Math.Clamp(FrameRules.CountOf(lastFrame),
                FrameRules.MinFrameDuration, PrefabRules.MaxFrameDuration));
            return prefab;
        }

        // The packed ROOTS only - a child's Layer is a distance from its own parent and says nothing
        // about where the selection sits. ValueRules.DefaultLayer when the selection has no root at
        // all, which cannot happen for a non-empty one but costs nothing to answer.
        private static int GetMinRootLayer(IReadOnlyDictionary<ObjectId, RectObject> source)
        {
            var min = int.MaxValue;

            foreach (var pair in source)
            {
                if (source.ContainsKey(pair.Value.ParentObjectId)) continue;
                if (pair.Value.Layer < min) min = pair.Value.Layer;
            }

            return min == int.MaxValue ? ValueRules.DefaultLayer : min;
        }

        // ONE PLAIN RectObject AND NOTHING ELSE. Exactly one root, because two nodes cannot both be
        // the root; and exactly the base type, because Prefab.Root IS a RectObject and a Shape, a
        // Text or an Effect carries fields it would have nowhere to put (a ShapeObject adds six, a
        // TextObject ten, an EffectObject one). Anything else gets a fresh root beside it, which
        // costs a node and loses nothing.
        private static ObjectId FindPromotableRoot(IReadOnlyDictionary<ObjectId, RectObject> source)
        {
            var rootId = ObjectId.Null;

            foreach (var pair in source)
            {
                if (source.ContainsKey(pair.Value.ParentObjectId)) continue;
                if (rootId.IsValid()) return ObjectId.Null;
                rootId = pair.Key;
            }

            if (!rootId.IsValid()) return ObjectId.Null;

            return source[rootId].GetModelType() == ObjectType.RectObject ? rootId : ObjectId.Null;
        }

        // The template-owned half, copied rather than moved: the source dictionary belongs to the
        // caller and an undo has to find it as it was. Span, Active and Layer are absent for the
        // reason PrefabRootUtils gives - they are the placement's, and two of them are pinned here
        // by RulePrefabRootFixed precisely because nothing ever copies them.
        private static void PromoteToRoot(RectObject root, RectObject promoted)
        {
            root.Name = promoted.Name;

            root.Positions = promoted.Positions.CopyList();
            root.Rotations = promoted.Rotations.CopyList();
            root.Scales = promoted.Scales.CopyList();
            root.Sizes = promoted.Sizes.CopyList();
            root.AnchorsMin = promoted.AnchorsMin.CopyList();
            root.AnchorsMax = promoted.AnchorsMax.CopyList();
            root.Pivots = promoted.Pivots.CopyList();
        }

        // Only the VALUES are ours to rename: a key is an id in the nested template's own scope and
        // means the same thing wherever the placement lives. An unmapped value is left as it is
        // rather than dropped - that is the nested-flat case, where the entry is itself a
        // materialized copy whose table already names ids in a scope this pack never saw.
        private static void RemapMaterializedIds(PrefabObject placement,
            IReadOnlyDictionary<ObjectId, ObjectId> idRemap)
        {
            if (placement.ObjectIds.Count == 0) return;

            var remapped = new Dictionary<ObjectId, ObjectId>(placement.ObjectIds.Count);
            foreach (var pair in placement.ObjectIds)
                remapped[pair.Key] = idRemap.TryGetValue(pair.Value, out var newOuterId)
                    ? newOuterId
                    : pair.Value;

            placement.ObjectIds = remapped;
        }
    }
}
