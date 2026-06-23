using BH.Core;
using BH.GameEditor.Values;
using BH.SDK.Models;

namespace BH.GameEditor.Base
{
    public abstract class UpdateValueOperation<TValue> : ILevelOperation
    {
        public TValue CurrentValue;

        private OperationValueCached<TValue> _cachedValueLevel;
        private OperationValueCached<TValue> _cachedValueMeta;
        private OperationValueCached<TValue> _cachedValueLevelState;
        
        public abstract string OperationNameKey { get; }
        
        public virtual void Init(TValue value)
        {
            CurrentValue = value;
        }
        public virtual void Reset()
        {
            CurrentValue = default;
            _cachedValueLevel.Reset();
            _cachedValueMeta.Reset();
            _cachedValueLevelState.Reset();
        }
        public virtual void Dispose()
        {
            Reset();
        }
        
        public void Redo(Level level)
        {
            var value = GetValue(level);
            _cachedValueLevel.Set(value); // save
            SetValue(level, CurrentValue);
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
            SetValue(meta, CurrentValue);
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
            SetValue(ref levelState, CurrentValue);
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