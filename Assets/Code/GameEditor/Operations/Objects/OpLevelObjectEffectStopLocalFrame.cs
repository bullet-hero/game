using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.Shared.Utils;

namespace BH.GameEditor.Operations.Objects
{
    // Custom LevelEditorOperation (not EditObjectOperation<int, EffectObject>) because the runtime
    // side stores this as a TIME (EffectConfigState.stopLocalTime), converted via the level's own
    // Framerate - EditObjectOperation's GetValue/SetValue(ref LevelState) pair has no access to
    // Level.Settings.Framerate, only EditObjectOperation's Level-side hooks do.
    public class OpLevelObjectEffectStopLocalFrame : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_object_effect_stop_local_frame";

        public ObjectId ObjectId { get; private set; } = ObjectId.Null;
        private int _value;
        private int _cachedValue;

        public void Init(ObjectId objectId, int value)
        {
            ObjectId = objectId;
            _value = value;
        }
        public override void Reset()
        {
            ObjectId = ObjectId.Null;
            _value = 0;
            _cachedValue = 0;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var obj = (EffectObject)level.Game.Objects[ObjectId];
            _cachedValue = obj.StopLocalFrame;
            obj.StopLocalFrame = _value;
            ApplyState(obj, level.Settings.Framerate, ref levelState);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var obj = (EffectObject)level.Game.Objects[ObjectId];
            obj.StopLocalFrame = _cachedValue;
            ApplyState(obj, level.Settings.Framerate, ref levelState);
        }

        private static void ApplyState(EffectObject obj, int framerate, ref LevelState levelState)
        {
            var state = levelState.EffectInstances.EffectConfigStates[obj.ObjectId];
            state.stopLocalTime = FrameUtils.ToTime(obj.StopLocalFrame, framerate);
            levelState.EffectInstances.EffectConfigStates[obj.ObjectId] = state;
        }
    }
}
