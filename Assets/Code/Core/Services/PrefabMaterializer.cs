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
    // Writes real, permanent, positively-id'd copies of a template's objects into the hosting scope;
    // edit-time only (GameEditor operations). MINTS outer ids from the host counter; the load-time
    // expander only reads them. Why: Docs/Editor/PREFAB_MODE.md, "PrefabMaterializer"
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

        // Refused past LevelRules.MaxObjectDepth: the runtime would compose against a mid-chain ancestor
        // (drawn in the wrong place, nothing thrown). Materializes NOTHING instead.
        private static bool RefuseTooDeep(PrefabObject placement, Prefab template, IObjectScope hostScope)
        {
            if (!HierarchyMath.WouldExceedDepth(hostScope, placement, template)) return false;

            BHLogger.LogError<PrefabMaterializer>(
                $"Prefab {placement.PrefabId.value} under object {placement.ObjectId.value} would " +
                $"nest deeper than {LevelRules.MaxObjectDepth} - not materialized");
            return true;
        }

        // The backstop under OpLevelObjectPrefabId's edge check: paste, duplicate and library import carry
        // a placement into a template without it. A level-hosted placement is never in a cycle.
        private static bool RefuseCycle(PrefabObject placement, IObjectScope hostScope, Level level)
        {
            var hostPrefabId = (hostScope as Prefab)?.PrefabId;
            if (!WouldCreateCycle(hostPrefabId, placement.PrefabId, level)) return false;

            BHLogger.LogError<PrefabMaterializer>(
                $"Prefab {placement.PrefabId.value} under object {placement.ObjectId.value} would " +
                "make a template place itself - not materialized");
            return true;
        }

        // Reserves the whole placement from the host counter before the first copy is written.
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

        // The core sync primitive after any edit inside a template: a pure function of its current content,
        // so an operation's Undo reverts every placement for free.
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

        // Genuine placements only: a materialized CHILD that is PrefabObject-typed has ObjectIds into the
        // INNER scope. Its id appears as a VALUE in another placement's ObjectIds in this scope.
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

        // Linear and hot (ModificationRecorder, inspector); read-only UI passes use a PlacementOwnerIndex.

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
            // A template too deep for its placement tears the copies down instead of refreshing them.
            if (RefuseTooDeep(placement, template, hostScope))
            {
                DestroyPlacement(placement, hostScope, syncLevelState, ref levelState);
                return;
            }

            // Mints only for NEW inner objects, so the count is known up front. Out of ids leaves the
            // placement STALE (still plays), not destroyed.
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

                // A Modification keyed to a removed inner object is dead weight: drop it too.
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

            // An outer id may have no LevelState entry (load order, an earlier partial failure): never crash.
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

        // Spans are LOCAL to the template: ToGlobalFrame (start + local - MinFrame), NOT Shifted (one frame
        // late). Only the start moves. The offset is subtracted here and in LevelStateBuilder: one statement
        // in two places. Docs/Editor/PREFAB_MODE.md
        private static void ApplyPlacementFrameOffset(RectObject outerObj, PrefabObject placement)
        {
            outerObj.Span = outerObj.Span.WithStart(
                placement.Span.ToGlobalFrame(outerObj.Span.StartFrame) - placement.PlacementOffset);
        }

        // Unset parent OR ObjectId.PrefabRoot parents to the placement; an explicit inner parent is
        // remapped, and a dangling one is left for the rules to flag.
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

        // Applied LAST so a direct edit on a materialized child keeps winning over a full-replace resync.
        private static void ApplyModifications(PrefabObject placement, IObjectScope hostScope)
        {
            foreach (var pair in placement.Modifications)
            {
                if (!PrefabRootUtils.TryGetModificationTarget(placement, hostScope, pair.Key.ObjectId,
                        out var outerObj)) continue;
                outerObj.Apply(pair.Value);
            }
        }

        // Would assigning the candidate to a placement hosted in hostPrefabId (null = level) make a cycle?
        public static bool WouldCreateCycle(PrefabId? hostPrefabId, PrefabId candidatePrefabId, Level level)
        {
            if (hostPrefabId == null) return false; // level-hosted placements can't create a prefab cycle
            if (hostPrefabId.Value == candidatePrefabId) return true;

            return ContainsPrefabTransitively(candidatePrefabId, hostPrefabId.Value, level, 0);
        }

        // The FORMAT's bound, not ResourceSettings.PrefabsMaxInheritanceLevel: a cycle belongs to the file.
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