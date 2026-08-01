using System.Collections.Generic;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Utils;

namespace BH.Core.Services
{
    // Placing (or editing) a prefab instance writes real, permanent, positively-id'd copies of the
    // referenced Prefab template's objects directly into the hosting scope (a level's GameLevel, or
    // another Prefab's own template if this placement is itself nested) - using that scope's own
    // IObjectIdCounter, the same one normal hand-placed objects use. A materialized child is a
    // completely ordinary object from every other system's point of view (selection, hierarchy,
    // timeline, LevelState) - there is no load-time resolution step anywhere, only these edit-time
    // operations, called exclusively from GameEditor operations (never from LevelStateBuilder).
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

            foreach (var innerObj in template.Objects.Values)
            {
                var outerObj = innerObj.Copy();
                outerObj.ObjectId = hostCounter.GetNextObjectId();
                hostScope.Objects.Add(outerObj.ObjectId, outerObj);
                placement.ObjectIds[innerObj.ObjectId] = outerObj.ObjectId;
            }

            RemapParents(placement, template, hostScope);
            ApplyModifications(placement, hostScope);

            if (!syncLevelState) return;
            var framerate = level.Settings.Framerate;
            foreach (var outerId in placement.ObjectIds.Values)
                _levelStateBuilder.AddObject(hostScope.Objects[outerId], ref levelState, framerate);
        }

        // Used for X -> null, and as the first half of X -> Y.
        public void DestroyPlacement(PrefabObject placement, IObjectScope hostScope,
            bool syncLevelState, ref LevelState levelState)
        {
            foreach (var outerId in placement.ObjectIds.Values)
            {
                hostScope.Objects.Remove(outerId);
                if (syncLevelState) _levelStateBuilder.RemoveObject(outerId, ref levelState);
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
            if (depth >= _resourceSettings.Prefabs_MaxInheritanceLevel) return;
            if (!level.Resources.Prefabs.TryGetValue(editedPrefabId, out var template)) return;

            var framerate = level.Settings.Framerate;

            var topLevelPlacements = FindPlacements(level.Game.Objects, editedPrefabId);
            foreach (var placement in topLevelPlacements)
                ResyncPlacement(placement, template, level.Game, level.Settings, framerate, true, ref levelState);

            foreach (var containingPrefab in level.Resources.Prefabs.Values)
            {
                var nestedPlacements = FindPlacements(containingPrefab.Objects, editedPrefabId);
                if (nestedPlacements.Count == 0) continue;

                foreach (var placement in nestedPlacements)
                    ResyncPlacement(placement, template, containingPrefab, containingPrefab, framerate, false, ref levelState);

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
            foreach (var obj in objects.Values)
                if (obj is PrefabObject other)
                    foreach (var outerId in other.ObjectIds.Values)
                        materializedChildIds.Add(outerId);

            var result = new List<PrefabObject>();
            foreach (var obj in objects.Values)
                if (obj is PrefabObject placement && placement.PrefabId == prefabId
                    && !materializedChildIds.Contains(placement.ObjectId))
                    result.Add(placement);
            return result;
        }

        private void ResyncPlacement(PrefabObject placement, Prefab template, IObjectScope hostScope,
            IObjectIdCounter hostCounter, int framerate, bool syncLevelState, ref LevelState levelState)
        {
            var changedOuterIds = new List<ObjectId>();

            foreach (var innerObj in template.Objects.Values)
            {
                if (placement.ObjectIds.TryGetValue(innerObj.ObjectId, out var outerId))
                {
                    // Existing - full replace (handles any field/keyframe change generically,
                    // regardless of concrete object type), preserving the stable outer id.
                    var refreshed = innerObj.Copy();
                    refreshed.ObjectId = outerId;
                    hostScope.Objects[outerId] = refreshed;
                    changedOuterIds.Add(outerId);
                }
                else
                {
                    // New inner object - mint a fresh, permanent outer id.
                    var outerObj = innerObj.Copy();
                    outerObj.ObjectId = hostCounter.GetNextObjectId();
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
            }

            RemapParents(placement, template, hostScope);
            ApplyModifications(placement, hostScope);

            if (!syncLevelState) return;

            if (removedOuterIds != null)
                foreach (var outerId in removedOuterIds)
                    _levelStateBuilder.RemoveObject(outerId, ref levelState);

            foreach (var outerId in changedOuterIds)
            {
                if (levelState.Instances.Instances.ContainsKey(outerId))
                    _levelStateBuilder.RemoveObject(outerId, ref levelState);
                _levelStateBuilder.AddObject(hostScope.Objects[outerId], ref levelState, framerate);
            }
        }

        // An inner object whose ParentObjectId is unset (Null) OR explicitly ObjectId.PrefabRoot both
        // auto-parent to the placement itself - PrefabRoot exists purely so the author can express
        // "attach to this prefab's root" explicitly in the picker (see ParentSelectorView) instead of
        // relying on the "null just happens to mean that here" fallback; the two are equivalent by
        // design (see ObjectId.PrefabRoot's own doc comment), not just coincidentally the same today.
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

        private static void ApplyModifications(PrefabObject placement, IObjectScope hostScope)
        {
            foreach (var pair in placement.Modifications)
            {
                if (!placement.ObjectIds.TryGetValue(pair.Key, out var outerId)) continue;
                if (!hostScope.Objects.TryGetValue(outerId, out var outerObj)) continue;
                outerObj.Apply(pair.Value);
            }
        }

        // Would assigning candidatePrefabId to a placement hosted inside hostPrefabId (null if the
        // placement is hosted directly by the level, which can never itself be part of a prefab
        // cycle) create a cycle? Checked once per edge as it's added (OpLevelObjectPrefabId), not by
        // re-validating the whole graph - the rest of the graph is assumed already-acyclic.
        public bool WouldCreateCycle(PrefabId? hostPrefabId, PrefabId candidatePrefabId, Level level)
        {
            if (hostPrefabId == null) return false; // level-hosted placements can't create a prefab cycle
            if (hostPrefabId.Value == candidatePrefabId) return true;

            return ContainsPrefabTransitively(candidatePrefabId, hostPrefabId.Value, level, 0);
        }

        private bool ContainsPrefabTransitively(PrefabId scanId, PrefabId searchForId, Level level, int depth)
        {
            if (depth >= _resourceSettings.Prefabs_MaxInheritanceLevel) return false;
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
