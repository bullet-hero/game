using BH.Core;
using BH.GameEditor.Values;
using BH.SDK.Models;
using BH.SDK.Models.Data;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;

namespace BH.GameEditor.Base
{
    /// <summary>
    /// EditObjectOperation's counterpart for a field that lives on a shared EffectData/EffectState
    /// resource (keyed by EffectId, see LevelState.EffectInstances.States) instead of on one
    /// RectObject instance (keyed by ObjectId). An EffectObject only references a reusable
    /// EffectData preset (see EffectId's own doc comment) - it no longer owns a copy of
    /// Core/Forces/Shape/Angle/Scale/Color/Config itself, so editing one of these fields is a
    /// resource edit and, by design, updates every EffectObject pointing at that EffectId.
    /// </summary>
    // Lets a caller holding only an open generic apply the edit to a DRAFT EffectData - the effect
    // resource editor edits a copy before Save, and it must not need the closed TValue to do so.
    public interface IEffectResourceOperation
    {
        void ApplyTo(EffectData effectData);
    }

    public abstract class EditEffectResourceOperation<TValue> : LevelEditorOperation, IEffectResourceOperation
    {
        public EffectId EffectId;
        public TValue Value;

        private OperationValueCached<TValue> _cachedValueLevel;
        private OperationValueCached<TValue> _cachedValueLevelState;

        public virtual void Init(EffectId effectId, TValue value)
        {
            EffectId = effectId;
            Value = value;
        }
        public override void Reset()
        {
            EffectId = EffectId.Null;
            Value = default;

            _cachedValueLevel.Reset();
            _cachedValueLevelState.Reset();
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (ActiveLevel) Redo(level);
            if (ActiveState) Redo(ref levelState);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (ActiveLevel) Undo(level);
            if (ActiveState) Undo(ref levelState);
        }

        public void Redo(Level level)
        {
            var effectData = level.Resources.Effects[EffectId];
            var value = GetValue(effectData);
            _cachedValueLevel.Set(value); // save
            SetValue(effectData, Value);
        }
        public void Undo(Level level)
        {
            var effectData = level.Resources.Effects[EffectId];
            SetValue(effectData, _cachedValueLevel.Get()); // return
        }

        public virtual bool ActiveLevel => false;
        protected virtual TValue GetValue(EffectData effectData) => throw new NotImplementedOperation();
        protected virtual void SetValue(EffectData effectData, TValue value) => throw new NotImplementedOperation();

        // Applies Value directly to a standalone EffectData, bypassing Level/LevelState/undo
        // entirely - used by InspectorEffect/Groups/* in "deferred" mode (a local draft EffectData
        // owned by EffectEditorView, committed as a single OpLevelUpdateEffectResource on Save)
        // instead of executing this operation against the real level.
        public void ApplyTo(EffectData effectData) => SetValue(effectData, Value);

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
