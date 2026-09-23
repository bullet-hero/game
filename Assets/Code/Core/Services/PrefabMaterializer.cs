using System.Collections.Generic;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.Core.Utils;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.SDK.Utils;
using BH.Shared.Logging;
using BH.Shared.Utils;

namespace BH.Core.Services
{
    // Placing (or editing) a prefab instance writes real, permanent, positively-id'd copies of the
    // referenced Prefab template's objects directly into the hosting scope (a level's GameLevel, or
    // another Prefab's own template if this placement is itself nested) - using that scope's own
    // IObjectIdCounter, the same one normal hand-placed objects use. A materialized child is a
    // completely ordinary object from every other system's point of view (selection, hierarchy,
    // timeline, LevelState), and everything here is an edit-time operation called exclusively from
    // GameEditor operations, never from LevelStateBuilder.
    //
    // THERE IS A LOAD-TIME STEP NOW, AND IT IS NOT THIS CLASS. The copies stopped reaching the file:
    // BH.SDK.Utils.PrefabVirtualizationUtils drops them before a write and rebuilds them after a
    // read, so by the time anything here runs the scope is flat again exactly as it used to be. The
    // division is worth keeping straight - this class MINTS outer ids from the host counter, because
    // that is when they are born; the expander only ever reads them out of placement.ObjectIds and
    // refuses rather than inventing one. Docs/Issues/PREFAB_VIRTUALIZATION_HISTORY.md is the record.
    public class PrefabMaterializer
    {
        private readonly LevelStateBuilder _levelStateBuilder;
        private readonly ResourceSettings _resourceSettings;

        public PrefabMaterializer(LevelStateBuilder levelStateBuilder, ResourceSettings resourceSettings)
        {
            _levelStateBuilder = levelStateBuilder;
            _resourceSettings = resourceSettings;
        }

        // Called when a placement's PrefabId is first assigned (null -> X). Creates one outer copy
        // per template object, minted from hostCounter, and records placement.ObjectIds.
        public void MaterializePlacement(PrefabObject placement, IObjectScope hostScope, IObjectIdCounter hostCounter,
            Level level, bool syncLevelState, ref LevelState levelState)
        {
            if (!level.Resources.Prefabs.TryGetValue(placement.PrefabId, out var template)) return;
            if (RefuseTooDeep(placement, template, hostScope)) return;
            if (RefuseCycle(placement, hostScope, level)) return;
            if (RefuseNoIds(placement, hostCounter, template.Objects.Count)) return;

            // OUTSIDE THE LOOP, ONCE, ONTO THE PLACEMENT ITSELF - the root is a FIELD of the
            // template and not an entry in Objects, which is the whole of what keeps the depth math
            // unchanged (see Prefab.Root). PrefabRootUtils owns which half of it travels.
            PrefabRootUtils.ApplyRoot(placement, template);

            foreach (var innerObj in template.Objects.Values)
            {
                var outerObj = innerObj.Copy();
                outerObj.ObjectId = hostCounter.GetNextObjectId();
                ApplyPlacementFrameOffset(outerObj, placement);
                hostScope.Objects.Add(outerObj.ObjectId, outerObj);
                placement.ObjectIds[innerObj.ObjectId] = outerObj.ObjectId;
            }

            RemapParents(placement, template, hostScope);
            ApplyModifications(placement, hostScope);

            if (!syncLevelState) return;
            var framerate = level.Settings.Fps;

            // THE PLACEMENT'S OWN ENTRY WENT STALE TOO, since ApplyRoot rewrote its tracks. Whoever
            // created the placement is what added it (OpLevelCreatePrefabObject), and a paste adds
            // it after this runs - hence a guard rather than an unconditional add.
            if (levelState.Instances.Instances.ContainsKey(placement.ObjectId))
            {
                _levelStateBuilder.RemoveObject(placement.ObjectId, ref levelState);
                _levelStateBuilder.AddObject(placement, hostScope, ref levelState, framerate);
            }

            foreach (var outerId in placement.ObjectIds.Values)
                _levelStateBuilder.AddObject(hostScope.Objects[outerId], hostScope, ref levelState, framerate);
        }

        // Materialization is the second edit that can deepen a parent chain (reparenting is the
        // other, see GameEditor's OpLevelObjectParent): the template's own internal depth stacks
        // onto the placement's, and nested templates stack again, each flattened into the host. Past
        // LevelRules.MaxObjectDepth the runtime composes an object against a mid-chain ancestor
        // instead of its root - drawn, but in the wrong place, with nothing thrown anywhere. Refusing
        // leaves the placement materializing NOTHING, which is visibly wrong and easy to act on,
        // rather than subtly wrong and easy to miss.
        private static bool RefuseTooDeep(PrefabObject placement, Prefab template, IObjectScope hostScope)
        {
            if (!HierarchyMath.WouldExceedDepth(hostScope, placement, template)) return false;

            BHLogger.LogError<PrefabMaterializer>(
                $"Prefab {placement.PrefabId.value} under object {placement.ObjectId.value} would " +
                $"nest deeper than {LevelRules.MaxObjectDepth} - not materialized");
            return true;
        }

        // THE BACKSTOP UNDER THE EDGE CHECK, not a duplicate of it. GameEditor's
        // OpLevelObjectPrefabId refuses a cyclic assignment outright and is where the author gets
        // told, but it is not the only way a placement lands inside a template: a PASTE or a
        // DUPLICATE carries an existing placement into whatever template is open, copying the edge
        // rather than assigning it (OpLevelPasteObjects), and a library import brings a whole
        // template with its own placements in it. Materializing one of those inside a template it
        // transitively contains would build an infinite subtree, so it materializes nothing
        // instead - visibly wrong and easy to act on, exactly as RefuseTooDeep argues.
        //
        // The host is a template only when the scope IS one; a level-hosted placement can never be
        // part of a prefab cycle, which is what WouldCreateCycle's null host means.
        private static bool RefuseCycle(PrefabObject placement, IObjectScope hostScope, Level level)
        {
            var hostPrefabId = (hostScope as Prefab)?.PrefabId;
            if (!WouldCreateCycle(hostPrefabId, placement.PrefabId, level)) return false;

            BHLogger.LogError<PrefabMaterializer>(
                $"Prefab {placement.PrefabId.value} under object {placement.ObjectId.value} would " +
                "make a template place itself - not materialized");
            return true;
        }

        // Every copy a placement materializes takes an id from the HOST's counter, and a placement
        // that minted half a template would leave a subtree missing whatever came after the id ran
        // out - with the remap recording only the half that got one. So the whole placement is
        // reserved before the first copy is written, in the same refuse-and-write-nothing shape as
        // the two above. See Core's ObjectIdBudget.
        private static bool RefuseNoIds(PrefabObject placement, IObjectIdCounter hostCounter, int count)
        {
            if (count <= 0) return false;
            return !ObjectIdBudget.TryReserve(hostCounter, count,
                $"Materializing prefab {placement.PrefabId.value} under object {placement.ObjectId.value}");
        }

        private static int CountNewInnerObjects(PrefabObject placement, Prefab template)
        {
            var count = 0;
            foreach (var innerId in template.Objects.Keys)
            {
                if (!placement.ObjectIds.ContainsKey(innerId)) count++;
            }

            return count;
        }

        // Used for X -> null, and as the first half of X -> Y.
        public void DestroyPlacement(PrefabObject placement, IObjectScope hostScope,
            bool syncLevelState, ref LevelState levelState)
        {
            foreach (var outerId in placement.ObjectIds.Values)
            {
                hostScope.Objects.Remove(outerId);
                // Defensive ContainsKey check - see ResyncPlacement's identical guard for why an
                // outer id can legitimately have no LevelState entry yet.
                if (syncLevelState && levelState.Instances.Instances.ContainsKey(outerId))
                    _levelStateBuilder.RemoveObject(outerId, ref levelState);
            }

            placement.ObjectIds.Clear();
        }

        // The core sync primitive - called after any edit lands inside a prefab template (see
        // Services.GameEditor's EditorExtensions Resync hook). Finds every placement anywhere in the
        // level referencing editedPrefabId (including nested inside OTHER prefab templates,
        // transitively) and reconciles its materialized set against the template's current content.
        // Undo needs no separate mechanism here: Resync is a pure function of the template's current
        // content, so calling it again after an operation's own Undo has reverted the template
        // naturally reverts every placement's materialized state too.
        public void Resync(PrefabId editedPrefabId, Level level, ref LevelState levelState)
            => ResyncRecursive(editedPrefabId, level, ref levelState, 0);

        private void ResyncRecursive(PrefabId editedPrefabId, Level level, ref LevelState levelState, int depth)
        {
            // Depth backstop only - the graph is expected to already be acyclic (validated when a
            // PrefabId is assigned, see WouldCreateCycle), this just guards against a bug upstream.
            if (depth >= _resourceSettings.PrefabsMaxInheritanceLevel) return;
            if (!level.Resources.Prefabs.TryGetValue(editedPrefabId, out var template)) return;

            var framerate = level.Settings.Fps;

            var topLevelPlacements = FindPlacements(level.Game.Objects, editedPrefabId);
            foreach (var placement in topLevelPlacements)
                ResyncPlacement(placement, template, level.Game, level.Settings, framerate, true, ref levelState);

            foreach (var containingPrefab in level.Resources.Prefabs.Values)
            {
                var nestedPlacements = FindPlacements(containingPrefab.Objects, editedPrefabId);
                if (nestedPlacements.Count == 0) continue;

                foreach (var placement in nestedPlacements)
                    ResyncPlacement(placement, template, containingPrefab, containingPrefab, framerate, false,
                        ref levelState);

                // This prefab's own Objects just changed - propagate outward to whatever placements
                // reference IT, recursively, until reaching real top-level placements (or nothing).
                ResyncRecursive(containingPrefab.PrefabId, level, ref levelState, depth + 1);
            }
        }

        // Only "genuine" placements need resyncing - a scope can also contain PrefabObject entries
        // that are themselves materialized CHILDREN of some other placement in the same scope (a
        // template with a nested placement flattens that nested placement's own children directly
        // into itself, see MaterializePlacement/ResyncPlacement - by the time an outer pass copies
        // the whole template, those already-flattened children come along as ordinary entries, one
        // of which happens to still be PrefabObject-typed). Such a copy's own ObjectIds refers to
        // ids in the ORIGINAL (inner) template's scope, not this one, and must never be resynced as
        // if it were an independent placement here - identified by: its id appears as a VALUE in
        // some other placement's ObjectIds within this same scope.
        private static List<PrefabObject> FindPlacements(Dictionary<ObjectId, RectObject> objects, PrefabId prefabId)
        {
            var materializedChildIds = new HashSet<ObjectId>();
            PrefabVirtualizationUtils.CollectMaterializedChildIds(objects, materializedChildIds);

            var result = new List<PrefabObject>();
            foreach (var obj in objects.Values)
                if (obj is PrefabObject placement && placement.PrefabId == prefabId
                                                  && !materializedChildIds.Contains(placement.ObjectId))
                    result.Add(placement);
            return result;
        }

        // Finds the placement (if any) within scope whose ObjectIds contains childId as a VALUE -
        // i.e. childId is one of that placement's own materialized copies. The linear scan is
        // O(placements * objects-per-placement) and IS on a hot path: ModificationRecorder asks it on
        // every override-capable edit, and the editor UI asks it per selected object, per override
        // field and per key lane on every edit. Operations use the scan (they mutate Objects and
        // ObjectIds while they run, so no index built beforehand can be trusted); read-only UI passes
        // hand in a PlacementOwnerIndex built for the same scope (LevelEditor.GetPlacementOwners).

        /// <summary> The placement owning materialized copy <paramref name="childId"/>, by linear scan. </summary>
        public static bool TryFindOwningPlacement(IObjectScope scope, ObjectId childId, out PrefabObject placement) =>
            TryFindOwningPlacement(scope, childId, null, out placement);

        /// <summary> As the scan overload, but answered from <paramref name="owners"/> when it was built
        /// for this very <paramref name="scope"/>; any other index is ignored. </summary>
        public static bool TryFindOwningPlacement(IObjectScope scope, ObjectId childId, PlacementOwnerIndex owners,
            out PrefabObject placement)
        {
            if (owners != null && ReferenceEquals(owners.Scope, scope))
                return owners.TryGetOwner(childId, out placement);

            foreach (var obj in scope.Objects.Values)
            {
                if (obj is not PrefabObject candidate) continue;
                foreach (var outerId in candidate.ObjectIds.Values)
                {
                    if (outerId != childId) continue;
                    placement = candidate;
                    return true;
                }
            }

            placement = null;
            return false;
        }

        private void ResyncPlacement(PrefabObject placement, Prefab template, IObjectScope hostScope,
            IObjectIdCounter hostCounter, int framerate, bool syncLevelState, ref LevelState levelState)
        {
            // A template that grew too deep for its placement's position in the hierarchy tears its
            // materialized copies down instead of refreshing them. Leaving them would keep rendering
            // a subtree the runtime can no longer compose correctly, and refreshing them would write
            // exactly the shape that is being refused.
            if (RefuseTooDeep(placement, template, hostScope))
            {
                DestroyPlacement(placement, hostScope, syncLevelState, ref levelState);
                return;
            }

            // A resync mints only for an inner object the placement has never seen - editing what a
            // template already holds costs nothing, which is what keeps this path proportional. The
            // count is therefore known before anything is written, so the whole resync declines
            // rather than refreshing some copies and failing to create others. The placement is left
            // STALE, not destroyed: stale content still plays, and unlike a depth breach there is
            // nothing structurally wrong with what is already on screen.
            if (RefuseNoIds(placement, hostCounter, CountNewInnerObjects(placement, template))) return;

            var changedOuterIds = new List<ObjectId>();

            // The placement IS the root's copy, so a resync refreshes it like any other copy - and
            // it goes through changedOuterIds for exactly that reason, rather than through a second
            // LevelState path of its own.
            PrefabRootUtils.ApplyRoot(placement, template);
            changedOuterIds.Add(placement.ObjectId);

            foreach (var innerObj in template.Objects.Values)
            {
                if (placement.ObjectIds.TryGetValue(innerObj.ObjectId, out var outerId))
                {
                    // Existing - full replace (handles any field/keyframe change generically,
                    // regardless of concrete object type), preserving the stable outer id.
                    var refreshed = innerObj.Copy();
                    refreshed.ObjectId = outerId;
                    ApplyPlacementFrameOffset(refreshed, placement);
                    hostScope.Objects[outerId] = refreshed;
                    changedOuterIds.Add(outerId);
                }
                else
                {
                    // New inner object - mint a fresh, permanent outer id.
                    var outerObj = innerObj.Copy();
                    outerObj.ObjectId = hostCounter.GetNextObjectId();
                    ApplyPlacementFrameOffset(outerObj, placement);
                    hostScope.Objects.Add(outerObj.ObjectId, outerObj);
                    placement.ObjectIds[innerObj.ObjectId] = outerObj.ObjectId;
                    changedOuterIds.Add(outerObj.ObjectId);
                }
            }

            List<ObjectId> staleInnerIds = null;
            foreach (var innerId in placement.ObjectIds.Keys)
            {
                if (template.Objects.ContainsKey(innerId)) continue;
                (staleInnerIds ??= new List<ObjectId>()).Add(innerId);
            }

            var removedOuterIds = staleInnerIds == null ? null : new List<ObjectId>(staleInnerIds.Count);
            if (staleInnerIds != null)
            {
                foreach (var innerId in staleInnerIds)
                {
                    var outerId = placement.ObjectIds[innerId];
                    hostScope.Objects.Remove(outerId);
                    placement.ObjectIds.Remove(innerId);
                    removedOuterIds.Add(outerId);
                }

                // An inner object removed from the template invalidates any Modification keyed to
                // it too - otherwise it stays as permanent dead weight in placement.Modifications,
                // never reachable by ApplyModifications again (ObjectIds no longer has that inner
                // id), yet never cleaned up on its own.
                List<ModificationKey> staleModificationKeys = null;
                foreach (var key in placement.Modifications.Keys)
                {
                    if (!staleInnerIds.Contains(key.ObjectId)) continue;
                    (staleModificationKeys ??= new List<ModificationKey>()).Add(key);
                }

                if (staleModificationKeys != null)
                    foreach (var key in staleModificationKeys)
                        placement.Modifications.Remove(key);
            }

            RemapParents(placement, template, hostScope);
            ApplyModifications(placement, hostScope);

            if (!syncLevelState) return;

            // Defensive ContainsKey check, mirroring changedOuterIds' own guard below: an outer id
            // can legitimately have no LevelState entry yet (e.g. a placement whose materialized
            // subtree was never fully synced - level load order, an earlier partial failure, or any
            // other divergence between hostScope.Objects and LevelState) - removing a stale
            // ObjectIds/hostScope.Objects entry must never crash on that, since there's simply
            // nothing left to clean up in LevelState for it either way.
            if (removedOuterIds != null)
                foreach (var outerId in removedOuterIds)
                    if (levelState.Instances.Instances.ContainsKey(outerId))
                        _levelStateBuilder.RemoveObject(outerId, ref levelState);

            foreach (var outerId in changedOuterIds)
            {
                if (levelState.Instances.Instances.ContainsKey(outerId))
                    _levelStateBuilder.RemoveObject(outerId, ref levelState);
                _levelStateBuilder.AddObject(hostScope.Objects[outerId], hostScope, ref levelState, framerate);
            }
        }

        // A template's own objects store their span LOCAL to the prefab's own timeline (0 =
        // the prefab's own start) - the exact same "local" relationship a keyframe's Frame has to
        // its owning object's span start (see FrameUtils.ToLocalFrame/ToGlobalFrame), and for the
        // same reason: it's what makes one template placeable at multiple different start frames and
        // still mean the same thing relative to each. Materialization is what resolves that into an
        // absolute frame in the hosting scope's own timeline, by adding the placement's own
        // span start as the anchor - keyframes themselves need no such adjustment, they're already
        // local to the (about-to-be-shifted) object's own span regardless of what it becomes.
        //
        // Only the start moves: a duration is the same number in any coordinate system, which is one
        // of the things the old start/end pair made easy to get wrong.
        //
        // IT IS ToGlobalFrame AND NOT Shifted, AND THE DIFFERENCE IS ONE WHOLE FRAME. A local frame
        // is a FRAME, not an offset: the placement's own first frame is local FrameRules.MinFrame,
        // so composing the two positions has to give the origin back exactly once
        // (ToGlobalFrame = start + local - MinFrame). Adding them outright counts it twice and puts
        // every copy one frame late. That is what commit bd95692c did when it moved this file onto
        // FrameSpan - it replaced a correct FrameUtils.ToGlobalFrame pair with Shifted - and it went
        // unnoticed for as long as the copies lived in the FILE, where an old span simply stayed put.
        // They are rebuilt on every read now (BH.SDK.Utils.PrefabVirtualizationUtils), so the formula
        // is applied to every level every time it opens, and the two halves must agree.
        //
        // THE OFFSET IS SUBTRACTED HERE AND NOWHERE ELSE for a copy, and the placement's own
        // instance origin is moved by the same number in LevelStateBuilder. The two are one
        // statement in two places: a placement plays its template from S - PlacementOffset, copies
        // and root-copied tracks alike, and letting them disagree slides a placement's own animation
        // against the content it places.
        private static void ApplyPlacementFrameOffset(RectObject outerObj, PrefabObject placement)
        {
            outerObj.Span = outerObj.Span.WithStart(
                placement.Span.ToGlobalFrame(outerObj.Span.StartFrame) - placement.PlacementOffset);
        }

        // An inner object whose ParentObjectId is unset (Null) OR explicitly ObjectId.PrefabRoot both
        // auto-parent to the placement itself, and the two arrive there from opposite directions now.
        // PrefabRoot is a REFERENCE: it names Prefab.Root, a real object whose own ObjectId is that
        // same value, and the placement is what that object materializes AS - so resolving it to
        // placement.ObjectId is translating an address, not substituting for a missing one. Null is
        // the fallback it used to be, kept because "no parent inside this template" means the same
        // thing (see ObjectId.PrefabRoot's own doc comment).
        // An inner object with an explicit inner-object ParentObjectId keeps pointing at whichever
        // OTHER inner object it named, remapped through this placement's own ObjectIds - if that
        // inner id no longer exists (a dangling reference), it's left unremapped (now invalid in
        // outer-space), exactly like a normal hand-authored object's dangling ParentObjectId: an
        // authoring error for the rule system to flag, not something silently fixed up here.
        private static void RemapParents(PrefabObject placement, Prefab template, IObjectScope hostScope)
        {
            foreach (var pair in placement.ObjectIds)
            {
                if (!template.Objects.TryGetValue(pair.Key, out var innerObj)) continue;
                if (!hostScope.Objects.TryGetValue(pair.Value, out var outerObj)) continue;

                var innerParentId = innerObj.ParentObjectId;
                outerObj.ParentObjectId = !innerParentId.IsValid() || innerParentId == ObjectId.PrefabRoot
                    ? placement.ObjectId
                    : placement.ObjectIds.GetValueOrDefault(innerParentId, innerParentId);
            }
        }

        // Re-applies this placement's own per-instance overrides (see PrefabObject.Modifications'
        // own doc comment) on top of the fresh template copy just written into hostScope - always
        // last, after every other materialize/resync step, so a direct edit on a materialized child
        // (recorded as a Modification by GameEditor's EditObjectOperation.RecordModification) keeps
        // winning over the template's own value instead of being silently overwritten by the next
        // "full replace" resync.
        private static void ApplyModifications(PrefabObject placement, IObjectScope hostScope)
        {
            foreach (var pair in placement.Modifications)
            {
                if (!PrefabRootUtils.TryGetModificationTarget(placement, hostScope, pair.Key.ObjectId,
                        out var outerObj)) continue;
                outerObj.Apply(pair.Value);
            }
        }

        // Would assigning candidatePrefabId to a placement hosted inside hostPrefabId (null if the
        // placement is hosted directly by the level, which can never itself be part of a prefab
        // cycle) create a cycle? Checked once per edge as it's added (OpLevelObjectPrefabId), not by
        // re-validating the whole graph - the rest of the graph is assumed already-acyclic.
        public static bool WouldCreateCycle(PrefabId? hostPrefabId, PrefabId candidatePrefabId, Level level)
        {
            if (hostPrefabId == null) return false; // level-hosted placements can't create a prefab cycle
            if (hostPrefabId.Value == candidatePrefabId) return true;

            return ContainsPrefabTransitively(candidatePrefabId, hostPrefabId.Value, level, 0);
        }

        // THE FORMAT'S BOUND, NOT THE DEVICE'S, and that is the one place the two part company.
        // ResourceSettings.PrefabsMaxInheritanceLevel exists to let a device nest LESS deeply than
        // the format allows, which is a sane thing to ask of materialization and a wrong thing to
        // ask of detection: a cycle is a property of the FILE, so a device configured lower would
        // simply stop seeing cycles that every other consumer of the same level still has. This walk
        // is bounded only to terminate, so the larger constant is also the safer one.
        private static bool ContainsPrefabTransitively(PrefabId scanId, PrefabId searchForId, Level level, int depth)
        {
            if (depth >= PrefabRules.MaxInheritanceLevel) return false;
            if (!level.Resources.Prefabs.TryGetValue(scanId, out var scan)) return false;

            foreach (var obj in scan.Objects.Values)
            {
                if (obj is not PrefabObject nested) continue;
                if (nested.PrefabId == searchForId) return true;
                if (ContainsPrefabTransitively(nested.PrefabId, searchForId, level, depth + 1)) return true;
            }

            return false;
        }
    }
}