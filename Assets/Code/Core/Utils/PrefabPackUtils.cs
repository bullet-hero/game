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
    // Inverse of PrefabFlattenUtils, defined by what PrefabMaterializer will do to the result: every rule
    // mirrors one there (spans local to the template, roots parent to PrefabRoot, layers stay as authored).
    // Free of Level/LevelState/Unity; PrefabPackService writes the template. Records: PREFAB_ROOT_HISTORY.md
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

        // A copy drops a placement's materialized children, a pack KEEPS them: a template stores nested
        // placements ALREADY materialized, FindPlacements recognizes a copy by its id among the owner's
        // ObjectIds values, and without them the next resync would mint a second set beside it.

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

            // Nothing packed leaves the model's own default alone (PrefabRules.DefaultFrameDuration), not one
            // frame.
            if (source == null || source.Count == 0) return prefab;

            startFrame = ObjectSubtreeUtils.GetMinStartFrame(source);

            // Layers rebase onto the root like spans onto the template's timeline: the lowest packed ROOT
            // lands on FirstContentLayer (Prefab.Root sits on zero), the offset goes to the placement.
            // PREFAB_MODE.md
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
                // Span and layer go to the PLACEMENT, name and tracks to the root (PrefabRootUtils). No
                // rebase: the promoted node IS the root, its own layer is the offset and its children are
                // already relative.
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

                // EVERY span moves, root or not: spans are absolute and ApplyPlacementFrameOffset adds the
                // start back onto every copy. Onto the template's OWN timeline, which starts at MinFrame.
                copy.Span = copy.Span.Shifted(FrameRules.MinFrame - startFrame);

                // ONLY A ROOT MOVES, for the reason a layer is parent-relative at all: a child's
                // Layer is already a distance from its own parent, and shifting it would move the
                // child away from a parent that moved with it.
                if (isRoot && !promotedId.IsValid())
                {
                    copy.Layer -= layerBase;
                    layer = layerBase;
                }

                // An anchor survives a promotion, not an ordinary pack: an ordinary root gets a parent the
                // author never chose (the placement), so the flag would state an intent about something else.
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

        // One plain RectObject and nothing else: two nodes cannot both be the root, and a Shape/Text/Effect
        // carries fields Prefab.Root has nowhere to put. Anything else gets a fresh root, which loses
        // nothing.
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

        // Copied, not moved: the caller's dictionary must be found as it was by an undo. Span, Active and
        // Layer are the placement's (PrefabRootUtils); two are pinned by RulePrefabRootFixed.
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

        // Only the VALUES are renamed: a key is an id in the nested template's own scope. An unmapped value
        // stays (the nested-flat case: a copy whose table names ids in a scope this pack never saw).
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
