using System.Collections.Generic;
using BH.Core;
using BH.Core.Services;
using BH.Core.Utils;
using BH.GameEditor.Base;
using BH.GameEditor.Values;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;

namespace BH.GameEditor.Operations.Objects
{
    // Exact inverse of OpLevelObjectPrefabFlatten (PrefabPackUtils holds the rules). The placement carries NO
    // name or transform (the template owns its root); this sets parent, span and layer. One operation, not a
    // group of three, and not IObjectTargetedOperation: Docs/Architecture/LEVEL_OPERATIONS.md
    public class OpLevelObjectPrefabPack : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_object_prefab_pack";

        private readonly List<ObjectId> _roots = new();
        private string _name;

        // "Mint once, replay forever": template, placement and removed objects are decided on the first Redo.
        private OperationValueCached<Prefab> _prefabCache;
        private OperationValueCached<PrefabObject> _placementCache;
        private readonly List<RectObject> _packed = new();

        // Build refused (nothing to pack, or no ids left): nothing is cached.
        public override bool WasRefused => !_prefabCache.Initialized;

        /// <summary> The placement created - valid right after Execute, for re-selecting it. </summary>
        public ObjectId CreatedObjectId =>
            _placementCache.Initialized ? _placementCache.Get().ObjectId : ObjectId.Null;

        /// <summary> The template created - valid right after Execute. </summary>
        public PrefabId CreatedPrefabId =>
            _prefabCache.Initialized ? _prefabCache.Get().PrefabId : PrefabId.Null;

        public void Init(IReadOnlyList<ObjectId> roots, string name)
        {
            _roots.Clear();
            for (var i = 0; i < roots.Count; i++)
                _roots.Add(roots[i]);
            _name = name;
        }

        public override void Reset()
        {
            _roots.Clear();
            _name = null;
            _prefabCache.Reset();
            _placementCache.Reset();
            _packed.Clear();
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var scope = TargetScope ?? level.Game;
            var syncLevelState = scope.Equals(level.Game);

            if (!_prefabCache.Initialized && !Build(level, scope)) return;

            var prefab = _prefabCache.Get();
            var placement = _placementCache.Get();

            level.Resources.Prefabs.Add(prefab.PrefabId, prefab);

            for (var i = 0; i < _packed.Count; i++)
            {
                scope.Objects.Remove(_packed[i].ObjectId);
                if (syncLevelState && levelState.Instances.Instances.ContainsKey(_packed[i].ObjectId))
                    StateBuilder.RemoveObject(_packed[i].ObjectId, ref levelState);
            }

            scope.Objects.Add(placement.ObjectId, placement);
            if (syncLevelState)
                StateBuilder.AddObject(placement, scope, ref levelState, level.Settings.Fps);

            // After the placement is in scope, not before: the copies are minted against it and
            // parented to it, exactly as in OpLevelCreatePrefabObject's own seeded branch.
            PrefabMaterializer.MaterializePlacement(placement, scope, TargetCounter ?? level.Settings,
                level, syncLevelState, ref levelState);
        }

        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!_prefabCache.Initialized) return;

            var scope = TargetScope ?? level.Game;
            var syncLevelState = scope.Equals(level.Game);
            var placement = _placementCache.Get();

            PrefabMaterializer.DestroyPlacement(placement, scope, syncLevelState, ref levelState);

            scope.Objects.Remove(placement.ObjectId);
            if (syncLevelState && levelState.Instances.Instances.ContainsKey(placement.ObjectId))
                StateBuilder.RemoveObject(placement.ObjectId, ref levelState);

            for (var i = 0; i < _packed.Count; i++)
            {
                scope.Objects.Add(_packed[i].ObjectId, _packed[i]);
                if (syncLevelState)
                    StateBuilder.AddObject(_packed[i], scope, ref levelState, level.Settings.Fps);
            }

            level.Resources.Prefabs.Remove(_prefabCache.Get().PrefabId);
        }

        // False means there was nothing to pack, and the operation then writes nothing at all - the
        // same shape OpLevelObjectPrefabFlatten.Collect has, and the reason both Redo paths start
        // with a cache check rather than with the scope.
        private bool Build(Level level, IObjectScope scope)
        {
            var source = PrefabPackUtils.Collect(scope, _roots);
            DropForeignMaterializedCopies(scope, source);
            if (source.Count == 0) return false;

            // The placement plus every copy it will materialize are reserved together, so a pack never leaves
            // a placement showing nothing. The template's own ids cost nothing (a fresh Prefab is its own
            // counter).
            var counter = TargetCounter ?? (IObjectIdCounter)level.Settings;
            if (!ObjectIdBudget.TryReserve(counter, source.Count + 1, "Packing objects into a prefab"))
                return false;

            var prefab = PrefabPackUtils.Pack(PrefabId.NewGuid(), _name, source, out var startFrame,
                out var layer);

            _packed.Clear();
            foreach (var id in source.Keys)
                _packed.Add(scope.Objects[id]);

            _prefabCache.Set(prefab);
            _placementCache.Set(new PrefabObject
            {
                ObjectId = counter.GetNextObjectId(),
                ParentObjectId = ResolveCommonParent(scope, source),
                // No name or transform: both are the template's (MaterializePlacement applies the root).
                // Layer and span come from the pack: an effective layer sums the chain, template frames are
                // local to the placement. The in-point is ZERO (the pack rebases onto the first frame).
                Layer = layer,
                Span = new FrameSpan(startFrame, prefab.Root.Span.FrameDuration),
                PrefabId = prefab.PrefabId,
                PlacementOffset = 0,
            });
            return true;
        }

        // A copy whose owning placement is NOT coming along stays: the owner's resync would write it back.
        // Surfaces refuse such objects (PrefabPackService.CanPack); this catches one reached as a CHILD of a
        // packable root.
        private static void DropForeignMaterializedCopies(IObjectScope scope,
            Dictionary<ObjectId, RectObject> source)
        {
            List<ObjectId> foreign = null;
            foreach (var id in source.Keys)
            {
                if (!PrefabMaterializer.TryFindOwningPlacement(scope, id, out var owner)) continue;
                if (source.ContainsKey(owner.ObjectId)) continue;
                (foreign ??= new List<ObjectId>()).Add(id);
            }

            if (foreign == null) return;
            foreach (var id in foreign)
                source.Remove(id);
        }

        // The placement inherits a parent only when every root agrees on one. READ OFF THE SCOPE, NOT THE
        // COPIES: Collect already cleared the parent of every object whose parent stayed behind.
        private static ObjectId ResolveCommonParent(IObjectScope scope,
            IReadOnlyDictionary<ObjectId, RectObject> source)
        {
            var resolved = ObjectId.Null;
            var first = true;

            foreach (var pair in source)
            {
                // Roots alone: a child's parent came along inside the template.
                if (pair.Value.ParentObjectId.IsValid()) continue;
                if (!scope.Objects.TryGetValue(pair.Key, out var original)) continue;

                if (first)
                {
                    resolved = original.ParentObjectId;
                    first = false;
                    continue;
                }

                if (resolved != original.ParentObjectId) return ObjectId.Null;
            }

            return resolved;
        }
    }
}