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
    public class OpLevelObjectEffectId : LevelEditorOperation, IObjectTargetedOperation
    {
        public override string OperationNameKey => "op_level_object_effect_id";

        public ObjectId ObjectId { get; private set; } = ObjectId.Null;
        ObjectId IObjectTargetedOperation.TargetObjectId => ObjectId;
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
            var scope = TargetScope ?? level.Game;
            var obj = (EffectObject)scope.Objects[ObjectId];
            _cachedValue = obj.EffectId;
            obj.EffectId = _value;
            // An object inside a Prefab template has no LevelState entry of its own to touch - see
            // KeyframeOperation's matching comment; the change reaches the canvas via
            // PrefabMaterializer.Resync instead (see EditorExtensions).
            if (scope == level.Game) ApplyState(obj, ref levelState);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var scope = TargetScope ?? level.Game;
            var obj = (EffectObject)scope.Objects[ObjectId];
            obj.EffectId = _cachedValue;
            if (scope == level.Game) ApplyState(obj, ref levelState);
        }

        private static void ApplyState(EffectObject obj, ref LevelState levelState)
        {
            var instance = levelState.EffectInstances.Instances[obj.ObjectId];
            instance.EffectId = obj.EffectId;
            levelState.EffectInstances.Instances[obj.ObjectId] = instance;
        }
    }
}
