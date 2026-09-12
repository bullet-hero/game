using System;
using System.Collections.Generic;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;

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
    //   no layer at all, since the placement lands on zero;
    // - the placement is created with an identity transform on layer 0, so authored layers stay as
    //   they are and LayerMath.GetGlobalLayer sums to what it summed to before.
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
        /// <paramref name="startFrame"/> is the frame the placement must be created at for the
        /// level to look unchanged.
        /// </summary>
        public static Prefab Pack(PrefabId prefabId, string name,
            IReadOnlyDictionary<ObjectId, RectObject> source, out int startFrame)
        {
            var prefab = new Prefab { PrefabId = prefabId, Name = name };

            startFrame = FrameRules.MinFrame;

            // NOTHING PACKED LEAVES THE MODEL'S OWN DEFAULT ALONE rather than clamping to one frame.
            // An empty template is not a template of length 1 - it is a template nothing has been
            // put in yet, and PrefabRules.DefaultFrameDuration is the timeline an author then gets
            // to author into.
            if (source == null || source.Count == 0) return prefab;

            startFrame = ObjectSubtreeUtils.GetMinStartFrame(source);

            var idRemap = new Dictionary<ObjectId, ObjectId>(source.Count);
            var copies = new List<RectObject>(source.Count);

            foreach (var pair in source)
            {
                var copy = pair.Value.Copy();
                copy.ObjectId = prefab.GetNextObjectId();
                idRemap[pair.Key] = copy.ObjectId;
                copies.Add(copy);
            }

            var lastFrame = FrameRules.NoFrame;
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

                if (isRoot)
                {
                    // An anchor means "this edge follows the parent's", and a root's parent is now
                    // the placement rather than whatever it was authored against - keeping the flag
                    // would state an intent about a parent the author never chose.
                    copy.Span = copy.Span.WithAnchors(FrameAnchor.None);
                    if (copy.Span.LastFrame > lastFrame) lastFrame = copy.Span.LastFrame;
                }

                if (copy is PrefabObject placement) RemapMaterializedIds(placement, idRemap);

                prefab.Objects.Add(copy.ObjectId, copy);
            }

            prefab.FrameDuration = Math.Clamp(FrameRules.CountOf(lastFrame),
                FrameRules.MinFrameDuration, PrefabRules.MaxFrameDuration);
            return prefab;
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
