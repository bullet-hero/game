using System.Linq;
using BH.Core;
using BH.GameEditor.Values;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;

namespace BH.GameEditor.Base
{
    public abstract class EditObjectOperation<TValue, TObject> : LevelEditorOperation
        where TObject : RectObject
    {
        public ObjectId ObjectId;
        public TValue Value;

        private OperationValueCached<TValue> _cachedValueLevel;
        private OperationValueCached<TValue> _cachedValueMeta;
        private OperationValueCached<TValue> _cachedValueLevelState;
        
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
            var obj = (TObject)level.Game.Objects[ObjectId];
            var value = GetValue(obj);
            _cachedValueLevel.Set(value); // save
            SetValue(obj, Value);
        }
        public void Undo(Level level)
        {
            var obj = (TObject)level.Game.Objects[ObjectId];
            SetValue(obj, _cachedValueLevel.Get()); // return
        }

        public virtual bool ActiveLevel => false;
        protected virtual TValue GetValue(TObject obj) => throw new NotImplementedOperation();
        protected virtual void SetValue(TObject obj, TValue value) => throw new NotImplementedOperation();
        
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