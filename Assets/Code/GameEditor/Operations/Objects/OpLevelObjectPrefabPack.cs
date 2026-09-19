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
    // The exact inverse of OpLevelObjectPrefabFlatten: a selection of ordinary objects leaves the
    // scope, becomes a template in Level.Resources.Prefabs, and a placement materializes it back in
    // their stead. The level looks and plays identically afterwards - that is the whole contract,
    // and PrefabPackUtils' own header lists the rules that keep it true.
    //
    // THE PLACEMENT CARRIES NO NAME AND NO TRANSFORM OF ITS OWN. A template owns its root now
    // (Prefab.Root), the placement IS that root's materialization, and PrefabRootUtils.ApplyRoot
    // writes the template-owned half onto it the moment MaterializePlacement runs - so writing
    // either here would be writing a value the next line overwrites. What this DOES set is the half
    // the placement owns: its parent, its span, and the layer the pack reports back.
    //
    // Packing a single plain Rect is the one shaped case: that node BECOMES the template's root,
    // under its own name and with its own keys, rather than sitting one level inside an empty
    // placement. The decision is PrefabPackUtils' (its header carries the two refusals); this only
    // spends the layer and the span it hands back. The same behaviour was tried once against a
    // model with no root and pulled back out - everything the Rect carried had to move onto an
    // anonymous placement and the node stopped existing in the hierarchy.
    // Docs/Issues/PREFAB_ROOT_HISTORY.md is the record.
    //
    // ONE OPERATION RATHER THAN A GROUP OF THREE, and not for convenience. The obvious composition -
    // OpLevelAddPrefabResource, N x OpLevelDeleteObject, OpLevelCreatePrefabObject - fails on the
    // last of the three: a created object hunts a free layer (FindFirstFreeLayer) and lives for
    // CreateObjectOperation.SecondsExists, whereas a packed placement must land on layer zero and
    // span exactly what it swallowed, or the content it now owns shifts in draw order and in time.
    // Deleting the originals cannot be composed either: a placement among them destroys its own
    // materialized copies, so a second delete addressed at one of those copies finds nothing left.
    //
    // Deliberately NOT IObjectTargetedOperation: like OpGroup and OpLevelPasteObjects it has no one
    // target, so LevelEditor.ResyncIfPrefabScoped's per-object case does not apply to it.
    public class OpLevelObjectPrefabPack : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_object_prefab_pack";

        private readonly List<ObjectId> _roots = new();
        private string _name;

        // Same "mint once, replay forever" contract CreateObjectOperation documents: the template,
        // the placement and the objects taken out of the scope are all decided on the first Redo and
        // replayed from here on, so a redo-after-undo restores identities rather than minting a
        // second template beside the first.
        private OperationValueCached<Prefab> _prefabCache;
        private OperationValueCached<PrefabObject> _placementCache;
        private readonly List<RectObject> _packed = new();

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

            // The placement plus every copy it is about to materialize, reserved together: packing
            // something that cannot then be materialized would leave a placement referencing a
            // template it shows nothing of. The template's OWN objects cost nothing here - a fresh
            // Prefab is its own id counter, starting at one (see PrefabPackUtils.Pack).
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
                // NO NAME AND NO TRANSFORM WRITTEN HERE. Both are the template's now - the placement
                // gets them from Prefab.Root the moment MaterializePlacement below runs, which is
                // also what makes a promoted group node keep its own name (PrefabPackUtils).
                //
                // The layer and the span are the placement's own, and both come from the pack rather
                // than from a constant: an effective layer is the sum of the whole chain and a
                // template's frames are local to its placement, so any other value here moves what
                // the placement now owns. A promotion hands back the node's layer, an ordinary pack
                // ValueRules.DefaultLayer.
                //
                // The in-point is ZERO and is written rather than left to the constructor, because
                // it is the one field here whose default is a decision: PrefabPackUtils.Pack rebases
                // every packed span onto the template's own first frame, so a fresh template is
                // played from its beginning by definition.
                Layer = layer,
                Span = new FrameSpan(startFrame, prefab.Root.Span.FrameDuration),
                PrefabId = prefab.PrefabId,
                PlacementOffset = 0,
            });
            return true;
        }

        // A copy whose owning placement is NOT coming along stays where it is: the owner's next
        // resync writes it straight back from the template, so packing it would leave the level with
        // both the copy and whatever the pack made of it. The selection surfaces refuse such an
        // object outright (PrefabPackService.CanPack); this catches the same object reached as a
        // CHILD of a packable root, which no surface can see.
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

        // The placement inherits a parent only when every root already agreed on one - two roots
        // under different parents have no common transform to keep, and picking either would move
        // half the selection into one it never had.
        //
        // READ OFF THE SCOPE, NOT OFF THE COLLECTED COPIES: Collect already cleared the parent of
        // every object whose own parent stayed behind (that is what makes the copy standalone), so
        // the copies say Null exactly where the answer is.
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