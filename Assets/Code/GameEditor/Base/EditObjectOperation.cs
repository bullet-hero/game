using BH.Core;
using BH.GameEditor.Values;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;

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
            // A side-channel LevelState write (e.g. OpLevelObjectColliderId's TextureInstances.Colliders)
            // is keyed by ObjectId in the level's own LevelState - an inner template id scoped to a
            // Prefab has no entry there at all (only a placement's materialized copy does). Skip it;
            // PrefabMaterializer.Resync (see EditorExtensions) propagates the change instead.
            if (ActiveState && (TargetScope ?? level.Game).Equals(level.Game)) Redo(ref levelState);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (ActiveLevel) Undo(level);
            if (ActiveState && (TargetScope ?? level.Game).Equals(level.Game)) Undo(ref levelState);
        }

        public void Redo(Level level)
        {
            var obj = (TObject)(TargetScope ?? level.Game).Objects[ObjectId];
            var value = GetValue(obj);
            _cachedValueLevel.Set(value); // save
            SetValue(obj, Value);
        }
        public void Undo(Level level)
        {
            var obj = (TObject)(TargetScope ?? level.Game).Objects[ObjectId];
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
