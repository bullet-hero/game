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
    // One operation, not N creates in an OpGroup: a paste inserts objects it was HANDED, and a subtree's
    // parent links become valid only once every id is minted. Not IObjectTargetedOperation (no one target,
    // like OpGroup).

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

        // `ignoredLayerOwners`: objects FOLDED out of the requesting timeline count as free lanes in the
        // layer hunt (as in CreateObjectOperation); null when the caller has no timeline. A split passes
        // none: it runs no search.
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

        // What it MINTED, not what it was handed: _source belongs to the clipboard and is handed to every
        // paste, so counting it would evict branches for memory that never comes back.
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