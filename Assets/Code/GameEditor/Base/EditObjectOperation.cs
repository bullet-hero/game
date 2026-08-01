using System.Collections.Generic;
using System.Linq;
using BH.Core;
using BH.GameEditor.Values;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;

namespace BH.GameEditor.Base
{
    public abstract class EditObjectOperation<TValue, TObject> : LevelEditorOperation, IObjectTargetedOperation
        where TObject : RectObject
    {
        public ObjectId ObjectId;
        public TValue Value;

        ObjectId IObjectTargetedOperation.TargetObjectId => ObjectId;

        private OperationValueCached<TValue> _cachedValueLevel;
        private OperationValueCached<TValue> _cachedValueMeta;
        private OperationValueCached<TValue> _cachedValueLevelState;

        // The template's own JsonProperty path this field corresponds to (see BH.SDK.Utils.
        // ModificationUtils/Names) - null (the default) means this field never participates in
        // Modification recording. See RecordModification's own comment for why/when this matters.
        protected virtual string ModificationPath => null;
        private PrefabObject _modifiedPlacement;
        private ObjectId _modifiedInnerId;
        private Modification _cachedModification;

        public virtual void Init(ObjectId objectId, TValue value)
        {
            ObjectId = objectId;
            Value = value;
        }
        public override void Reset()
        {
            ObjectId = ObjectId.Null;
            Value = default;

            _cachedValueLevel.Reset();
            _cachedValueMeta.Reset();
            _cachedValueLevelState.Reset();

            _modifiedPlacement = null;
            _modifiedInnerId = ObjectId.Null;
            _cachedModification = null;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (ActiveLevel) Redo(level);
            // A side-channel LevelState write (e.g. OpLevelObjectColliderId's TextureInstances.Colliders)
            // is keyed by ObjectId in the level's own LevelState - an inner template id scoped to a
            // Prefab has no entry there at all (only a placement's materialized copy does). Skip it;
            // PrefabMaterializer.Resync (see EditorExtensions) propagates the change instead.
            if (ActiveState && (TargetScope ?? level.Game) == level.Game) Redo(ref levelState);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (ActiveLevel) Undo(level);
            if (ActiveState && (TargetScope ?? level.Game) == level.Game) Undo(ref levelState);
        }
        
        public void Redo(Level level)
        {
            var obj = (TObject)(TargetScope ?? level.Game).Objects[ObjectId];
            var value = GetValue(obj);
            _cachedValueLevel.Set(value); // save
            SetValue(obj, Value);

            RecordModification(level);
        }
        public void Undo(Level level)
        {
            var obj = (TObject)(TargetScope ?? level.Game).Objects[ObjectId];
            SetValue(obj, _cachedValueLevel.Get()); // return

            RevertModification();
        }

        public virtual bool ActiveLevel => false;
        protected virtual TValue GetValue(TObject obj) => throw new NotImplementedOperation();
        protected virtual void SetValue(TObject obj, TValue value) => throw new NotImplementedOperation();

        // A direct, level-scoped edit (TargetScope == level.Game, i.e. NOT inside Prefab Mode) that
        // lands on a MATERIALIZED CHILD of some placement must also be recorded as a Modification
        // on that placement, or the override would be silently discarded the next time ANYTHING in
        // the owning template changes - ResyncPlacement fully replaces every materialized copy from
        // the template on every edit (see PrefabMaterializer's own doc comment); ApplyModifications
        // is what re-applies stored overrides afterward. Prefab-Mode edits (TargetScope is the
        // Prefab itself) edit the template directly and need no such recording. Re-derived on every
        // Redo (not just the first), mirroring _cachedValueLevel's own "capture what was there right
        // before this specific application" semantics.
        private void RecordModification(Level level)
        {
            _modifiedPlacement = null;
            _cachedModification = null;
            if (ModificationPath == null) return;
            // TargetScope is non-null for virtually every UI-triggered edit (EditorExtensions.
            // Execute always pins it, to level.Game itself for the ordinary case - see
            // LevelEditorOperation.TargetScope's own doc comment) - a plain null check here would
            // skip recording for every single edit, including the exact level-scope case this
            // exists for. Only skip when the edit landed INSIDE a Prefab template - that's the
            // template itself being edited directly, not a materialized child override.
            if (TargetScope is Prefab) return;
            // Fully-qualified: this class already inherits an instance PROPERTY named
            // PrefabMaterializer (see LevelEditorOperation) - TryFindOwningPlacement is a static
            // method on the TYPE of the same name, which C# cannot resolve through that property
            // (CS0176), hence the explicit namespace instead of a plain PrefabMaterializer.Xxx call.
            if (!BH.Core.Services.PrefabMaterializer.TryFindOwningPlacement(level.Game, ObjectId, out var placement)) return;
            if (!TryGetInnerId(placement, ObjectId, out var innerId)) return;

            _modifiedPlacement = placement;
            _modifiedInnerId = innerId;
            _cachedModification = placement.Modifications.GetValueOrDefault(innerId);
            placement.Modifications[innerId] = new Modification(innerId, ModificationPath, Value);
        }
        private void RevertModification()
        {
            if (_modifiedPlacement == null) return;

            if (_cachedModification != null) _modifiedPlacement.Modifications[_modifiedInnerId] = _cachedModification;
            else _modifiedPlacement.Modifications.Remove(_modifiedInnerId);
        }
        private static bool TryGetInnerId(PrefabObject placement, ObjectId outerId, out ObjectId innerId)
        {
            foreach (var pair in placement.ObjectIds)
            {
                if (pair.Value != outerId) continue;
                innerId = pair.Key;
                return true;
            }
            innerId = ObjectId.Null;
            return false;
        }
        
        public void Redo(ref LevelState levelState)
        {
            var value = GetValue(ref levelState);
            _cachedValueLevelState.Set(value); // save
            SetValue(ref levelState, Value);
        }
        public void Undo(ref LevelState levelState)
        {
            SetValue(ref levelState, _cachedValueLevelState.Get()); // return
        }

        public virtual bool ActiveState => false;
        protected virtual TValue GetValue(ref LevelState levelState) => throw new NotImplementedOperation();
        protected virtual void SetValue(ref LevelState levelState, TValue value) => throw new NotImplementedOperation();
    }
}