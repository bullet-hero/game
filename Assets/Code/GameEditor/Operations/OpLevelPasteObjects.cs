using System.Collections.Generic;
using BH.Core;
using BH.Core.Utils;
using BH.GameEditor.Base;
using BH.GameEditor.Values;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;

namespace BH.GameEditor.Operations
{
    // One operation rather than N pooled CreateObjectOperations in an OpGroup, for two reasons that
    // are both about identity: a paste inserts objects it was HANDED (CreateObjectOperation builds
    // its own and has no way to take one), and a whole subtree's internal parent links only become
    // valid once every id in it has been minted, which is a single step by construction.
    //
    // Deliberately NOT IObjectTargetedOperation: like OpGroup, it has no one target, so
    // LevelEditor.ResyncIfPrefabScoped's per-object case does not apply to it. What DOES apply is
    // its TargetScope being a Prefab, and that case needs nothing from here.

    /// <summary>
    /// Inserts a deep copy of a clipboard's object set into the pinned scope, aligned so its
    /// earliest object starts at the requested frame. Undo removes exactly what it added.
    /// </summary>
    public class OpLevelPasteObjects : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_paste_objects";

        private IReadOnlyDictionary<ObjectId, RectObject> _source;
        private int _targetFrame;
        private ObjectId _parentId;
        private ICollection<ObjectId> _ignoredLayerOwners;

        // Same "mint once, replay forever" contract CreateObjectOperation documents: an id handed
        // out on the first Redo is the object's identity from then on, so a redo-after-undo must
        // re-insert the very same instances rather than materialize a second copy.
        private OperationValueCached<List<RectObject>> _createdCache;

        // WHAT THE AUTHOR CANNOT SEE DOES NOT PUSH THE COPY UP. `ignoredLayerOwners` is the set of
        // objects FOLDED out of the timeline that made the request, and their lanes count as free
        // when the layer hunt runs - the same set and the same reason CreateObjectOperation takes
        // one. A folded prefab of thirty objects is thirty lanes that are not drawn, so climbing
        // over them dropped the paste far above anything the author can point at. Overlapping
        // hidden content is legal authored data and is the trade the fold already makes.
        //
        // Null is what a caller with no view of the timeline passes. A SPLIT passes nothing at all
        // because it runs no search - see ObjectSubtreeUtils.MaterializePreserving.
        public void Init(IReadOnlyDictionary<ObjectId, RectObject> source, int targetFrame, ObjectId parentId,
            ICollection<ObjectId> ignoredLayerOwners = null)
        {
            _source = source;
            _targetFrame = targetFrame;
            _parentId = parentId;
            _ignoredLayerOwners = ignoredLayerOwners;
        }

        public override void Reset()
        {
            _source = null;
            _targetFrame = FrameRules.NoFrame;
            _parentId = ObjectId.Null;
            _ignoredLayerOwners = null;
            _createdCache.Reset();
        }

        // WHAT IT MINTED, NOT WHAT IT WAS HANDED. _source belongs to the clipboard, which holds it
        // whether this node lives or dies and hands the SAME dictionary to every paste of it -
        // counting it would charge ten pastes ten times for one copy and evict branches for memory
        // that was never going to come back. See the base's header.
        public override int RetainedObjects =>
            _createdCache.Initialized ? _createdCache.Get().Count : 0;

        /// <summary> What the paste inserted - valid right after Execute, for re-selecting it. </summary>
        public IReadOnlyList<RectObject> Created =>
            _createdCache.Initialized ? _createdCache.Get() : null;

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var scope = TargetScope ?? level.Game;
            var syncLevelState = scope == level.Game;
            var framerate = level.Settings.Fps;

            List<RectObject> created;
            if (_createdCache.Initialized)
            {
                created = _createdCache.Get();
                for (var i = 0; i < created.Count; i++)
                    scope.Objects.Add(created[i].ObjectId, created[i]);
            }
            else
            {
                if (_source == null || _source.Count == 0) return;

                // The whole paste or none of it - Materialize mints one id per copy and there is no
                // half-pasted state worth having. Undo is already a no-op when nothing was cached.
                var counter = TargetCounter ?? (IObjectIdCounter)level.Settings;
                if (!ObjectIdBudget.TryReserve(counter, _source.Count, "Pasting objects")) return;

                created = new List<RectObject>(_source.Count);
                ObjectSubtreeUtils.Materialize(_source, scope, counter,
                    _targetFrame, _parentId, created, _ignoredLayerOwners);
                _createdCache.Set(created);
            }

            if (syncLevelState)
            {
                for (var i = 0; i < created.Count; i++)
                    StateBuilder.AddObject(created[i], scope, ref levelState, framerate);
            }

            // After the copies are in scope, not before: a placement's materialized children are
            // minted from the same counter and parented to the copy, so the copy has to exist first.
            for (var i = 0; i < created.Count; i++)
            {
                if (created[i] is not PrefabObject placement) continue;
                if (!placement.PrefabId.IsEnabled()) continue;

                PrefabMaterializer.MaterializePlacement(placement, scope,
                    TargetCounter ?? level.Settings, level, syncLevelState, ref levelState);
            }
        }

        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!_createdCache.Initialized) return;

            var scope = TargetScope ?? level.Game;
            var syncLevelState = scope == level.Game;
            var created = _createdCache.Get();

            for (var i = 0; i < created.Count; i++)
            {
                if (created[i] is not PrefabObject placement) continue;
                PrefabMaterializer.DestroyPlacement(placement, scope, syncLevelState, ref levelState);
            }

            for (var i = 0; i < created.Count; i++)
            {
                scope.Objects.Remove(created[i].ObjectId);
                if (syncLevelState) StateBuilder.RemoveObject(created[i].ObjectId, ref levelState);
            }
        }
    }
}