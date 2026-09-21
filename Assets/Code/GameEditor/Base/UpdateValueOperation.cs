using BH.Core;
using BH.GameEditor.Values;
using BH.SDK.Models;

namespace BH.GameEditor.Base
{
    public abstract class UpdateValueOperation<TValue> : LevelEditorOperation
    {
        public TValue Value;

        private OperationValueCached<TValue> _cachedValueLevel;
        private OperationValueCached<TValue> _cachedValueMeta;
        private OperationValueCached<TValue> _cachedValueLevelState;
        
        public virtual void Init(TValue value)
        {
            Value = value;
        }
        public override void Reset()
        {
            Value = default;
            
            _cachedValueLevel.Reset();
            _cachedValueMeta.Reset();
            _cachedValueLevelState.Reset();
        }

        // No object and no track here - this family edits the level or its metadata, so the
        // written value is the whole of what the name does not already say.
        public override string Describe(Level level) => OperationDetails.Value(Value);

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (ActiveLevel)      Redo(level);
            if (ActiveMeta)       Redo(meta);
            if (ActiveLevelState) Redo(ref levelState);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (ActiveLevel)      Undo(level);
            if (ActiveMeta)       Undo(meta);
            if (ActiveLevelState) Undo(ref levelState);
        }
        
        public void Redo(Level level)
        {
            var value = GetValue(level);
            _cachedValueLevel.Set(value); // save
            SetValue(level, Value);
        }
        public void Undo(Level level)
        {
            SetValue(level, _cachedValueLevel.Get()); // return
        }

        public virtual bool ActiveLevel => false;
        protected virtual TValue GetValue(Level level) => throw new NotImplementedOperation();
        protected virtual void SetValue(Level level, TValue value) => throw new NotImplementedOperation();

        public void Redo(LevelMeta meta)
        {
            var value = GetValue(meta);
            _cachedValueMeta.Set(value); // save
            SetValue(meta, Value);
        }
        public void Undo(LevelMeta meta)
        {
            SetValue(meta, _cachedValueMeta.Get()); // return
        }

        public virtual bool ActiveMeta => false;
        protected virtual TValue GetValue(LevelMeta meta) => throw new NotImplementedOperation();
        protected virtual void SetValue(LevelMeta meta, TValue value) => throw new NotImplementedOperation();
        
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

        public virtual bool ActiveLevelState => false;
        protected virtual TValue GetValue(ref LevelState levelState) => throw new NotImplementedOperation();
        protected virtual void SetValue(ref LevelState levelState, TValue value) => throw new NotImplementedOperation();
    }
}