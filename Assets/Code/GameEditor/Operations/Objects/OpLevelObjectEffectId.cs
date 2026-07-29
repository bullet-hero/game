using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Operations.Objects
{
    // Custom LevelEditorOperation (not EditObjectOperation<EffectId, EffectObject>) because
    // applying the new EffectId also needs to update the runtime EffectInstance's own cached
    // EffectId (levelState.EffectInstances.Instances[objectId]) in lockstep with the model's own
    // EffectId field - see ApplyState below. Same shape as OpLevelObjectColliderId.
    public class OpLevelObjectEffectId : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_object_effect_id";

        public ObjectId ObjectId { get; private set; } = ObjectId.Null;
        private EffectId _value;
        private EffectId _cachedValue;

        public void Init(ObjectId objectId, EffectId value)
        {
            ObjectId = objectId;
            _value = value;
        }
        public override void Reset()
        {
            ObjectId = ObjectId.Null;
            _value = EffectId.Null;
            _cachedValue = EffectId.Null;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var obj = (EffectObject)level.Game.Objects[ObjectId];
            _cachedValue = obj.EffectId;
            obj.EffectId = _value;
            ApplyState(obj, ref levelState);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var obj = (EffectObject)level.Game.Objects[ObjectId];
            obj.EffectId = _cachedValue;
            ApplyState(obj, ref levelState);
        }

        private static void ApplyState(EffectObject obj, ref LevelState levelState)
        {
            var instance = levelState.EffectInstances.Instances[obj.ObjectId];
            instance.EffectId = obj.EffectId;
            levelState.EffectInstances.Instances[obj.ObjectId] = instance;
        }
    }
}
