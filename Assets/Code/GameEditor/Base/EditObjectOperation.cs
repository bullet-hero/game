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

        // The stable ModificationFields id this field corresponds to - None (the default) means
        // this field never participates in Modification recording. See RecordModification's own
        // comment for why/when this matters. A NUMBER rather than the JSON key it used to be: the
        // key's spelling is free to change, and three fields were opted in under a spelling their
        // model never declared, so the override was recorded, saved and never applied.
        protected virtual int ModificationField => ModificationFields.None;

        // WHAT GETS RECORDED, for the one case where it is not this operation's own Value. A field
        // id and the value stored under it must have the same TYPE - ModificationValues.TryConvert
        // answers false otherwise, silently, and the override is then written, saved, listed as
        // present and never applied. OpLevelObjectSpan is the only overrider so far: it writes a
        // whole FrameSpan but records a placement's DURATION, which is an int.

        /// <summary> The value recorded under <see cref="ModificationField"/>. </summary>
        protected virtual object ModificationValue => Value;

        // Opt-in exactly like ModificationField above: a field whose value can move a ShapeObject's
        // Auto shader verdict says so here and the base keeps LevelState in step. Declared on the
        // base rather than left to each leaf's Redo/Undo because forgetting it is silent - see
        // ShapeVerdictResync, and ResyncShaderVerdict below for why it is scope-gated.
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
            // A side-channel LevelState write (e.g. OpLevelObjectColliderId's ShapeInstances.Colliders)
            // is keyed by ObjectId in the level's own LevelState - an inner template id scoped to a
            // Prefab has no entry there at all (only a placement's materialized copy does). Skip it;
            // PrefabMaterializer.Resync (see EditorExtensions) propagates the change instead.
            if (ActiveState && (TargetScope ?? level.Game).Equals(level.Game)) Redo(ref levelState);
            ResyncShaderVerdict(level, ref levelState);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (ActiveLevel) Undo(level);
            if (ActiveState && (TargetScope ?? level.Game).Equals(level.Game)) Undo(ref levelState);
            ResyncShaderVerdict(level, ref levelState);
        }

        // Gated on the scope for the same reason every other LevelState write above is, and here it
        // is not merely a wasted lookup: ObjectId numbering is scope-relative (every IObjectScope
        // mints from 1), so a template-inner id can collide with an unrelated level object's id.
        // Resyncing against the template's object would then overwrite THAT object's verdict with a
        // reading taken from a different object entirely. A template edit reaches the canvas through
        // PrefabMaterializer.Resync instead, which re-adds every materialized copy through
        // StateBuilder.AddObject and resolves the verdict there.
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

        // An edit that lands on a MATERIALIZED CHILD of some placement must also be recorded as a
        // Modification on that placement, or the override would be silently discarded the next time
        // ANYTHING in the owning template changes - ResyncPlacement fully replaces every materialized
        // copy from the template on every edit (see PrefabMaterializer's own doc comment);
        // ApplyModifications is what re-applies stored overrides afterward. This applies both to a
        // direct level-scoped edit (TargetScope == level.Game) AND to a Prefab-Mode edit that lands
        // on one of the ACTIVE template's own NESTED placements' already-flattened children -
        // ModificationRecorder.Record no-ops correctly on its own whenever the edited object is
        // scope's own natively-authored content (TryFindOwningPlacement finds nothing), which is the
        // only case that must record no override; see ModificationRecorder's own doc comment.
        // Re-derived on every Redo (not just the first), mirroring _cachedValueLevel's own "capture
        // what was there right before this specific application" semantics.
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
