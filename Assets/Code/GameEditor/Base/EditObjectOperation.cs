using System.Collections.Generic;
using BH.Core;
using BH.GameEditor.Values;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Utils;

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

        // The stable ModificationFields id of this field; None = never recorded as a Modification. A NUMBER,
        // not a JSON key: a key's spelling may change (Docs/Issues/MODIFICATION_FIELD_IDS_HISTORY.md).
        protected virtual int ModificationField => ModificationFields.None;

        // What gets recorded when it is not Value. A field id and its stored value must share a TYPE, or
        // ModificationValues.TryConvert fails silently and the override is saved, listed and never applied.
        // OpLevelObjectSpan is the only overrider: it writes a FrameSpan but records the DURATION (an int).

        /// <summary> The value recorded under <see cref="ModificationField"/>. </summary>
        protected virtual object ModificationValue => Value;

        // Opt-in like ModificationField: a field that can move a ShapeObject's Auto shader verdict says so
        // and the base keeps LevelState in step (forgetting it in a leaf is silent; see ShapeVerdictResync).
        protected virtual bool ResyncsShaderVerdict => false;

        private PrefabObject _modifiedPlacement;
        private ModificationKey _modifiedKey;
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
            _modifiedKey = default;
            _cachedModification = null;
        }

        // The FIELD rather than the value alone: one operation type per field means the name
        // already says which, but the name is a sentence and this line is what an author scans.
        public override string Describe(Level level) => OperationDetails.Join(
            OperationDetails.Object(TargetScope ?? level?.Game, ObjectId),
            OperationDetails.Field(ModificationField),
            OperationDetails.Value(Value));

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (ActiveLevel) Redo(level);
            // A side-channel LevelState write is keyed by ObjectId in the level's own state; a template-inner
            // id has no entry there. PrefabMaterializer.Resync propagates the change instead.
            if (ActiveState && (TargetScope ?? level.Game).Equals(level.Game)) Redo(ref levelState);
            ResyncShaderVerdict(level, ref levelState);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (ActiveLevel) Undo(level);
            if (ActiveState && (TargetScope ?? level.Game).Equals(level.Game)) Undo(ref levelState);
            ResyncShaderVerdict(level, ref levelState);
        }

        // Scope-gated like every LevelState write: ObjectId numbering is scope-relative, so a template-inner
        // id can collide with a level object's and the resync would overwrite THAT object's verdict.
        private void ResyncShaderVerdict(Level level, ref LevelState levelState)
        {
            if (!ResyncsShaderVerdict) return;
            if (!(TargetScope ?? level.Game).Equals(level.Game)) return;
            ShapeVerdictResync.Resync(level.Game, ObjectId, ref levelState);
        }

        public void Redo(Level level)
        {
            var obj = (TObject)(TargetScope ?? level.Game).GetObject(ObjectId);
            var value = GetValue(obj);
            _cachedValueLevel.Set(value); // save
            SetValue(obj, Value);

            RecordModification(level);
        }
        public void Undo(Level level)
        {
            var obj = (TObject)(TargetScope ?? level.Game).GetObject(ObjectId);
            SetValue(obj, _cachedValueLevel.Get()); // return

            RevertModification();
        }

        public virtual bool ActiveLevel => false;
        protected virtual TValue GetValue(TObject obj) => throw new NotImplementedOperation();
        protected virtual void SetValue(TObject obj, TValue value) => throw new NotImplementedOperation();

        // An edit on a MATERIALIZED CHILD is also recorded as a Modification on its placement, or the next
        // Resync discards it (Base/CLAUDE.md, "Per-instance prefab overrides"). Re-derived on every Redo,
        // like _cachedValueLevel; Record itself no-ops on a scope's own authored content.
        private void RecordModification(Level level)
        {
            if (ModificationField == ModificationFields.None)
            {
                _modifiedPlacement = null;
                return;
            }
            ModificationRecorder.Record(TargetScope ?? level.Game, ObjectId, ModificationField, ModificationValue,
                out _modifiedPlacement, out _modifiedKey, out _cachedModification);
        }
        private void RevertModification() => ModificationRecorder.Revert(_modifiedPlacement, _modifiedKey, _cachedModification);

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
