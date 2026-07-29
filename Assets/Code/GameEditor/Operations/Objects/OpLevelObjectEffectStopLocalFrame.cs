using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.Shared.Utils;

namespace BH.GameEditor.Operations.Objects
{
    // Custom LevelEditorOperation (not EditEffectResourceOperation<int>) because the runtime side
    // stores this as a TIME (EffectConfigState.stopLocalTime), converted via the level's own
    // Framerate - EditEffectResourceOperation's GetValue/SetValue(ref LevelState) pair has no
    // access to Level.Settings.Framerate, only the Level-side hooks do.
    public class OpLevelObjectEffectStopLocalFrame : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_object_effect_stop_local_frame";

        public EffectId EffectId { get; private set; } = EffectId.Null;
        private int _value;
        private int _cachedValue;

        public void Init(EffectId effectId, int value)
        {
            EffectId = effectId;
            _value = value;
        }
        public override void Reset()
        {
            EffectId = EffectId.Null;
            _value = 0;
            _cachedValue = 0;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var effectData = level.Resources.Effects[EffectId];
            _cachedValue = effectData.StopLocalFrame;
            effectData.StopLocalFrame = _value;
            ApplyState(EffectId, effectData.StopLocalFrame, level.Settings.Framerate, ref levelState);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var effectData = level.Resources.Effects[EffectId];
            effectData.StopLocalFrame = _cachedValue;
            ApplyState(EffectId, effectData.StopLocalFrame, level.Settings.Framerate, ref levelState);
        }

        private static void ApplyState(EffectId effectId, int stopLocalFrame, int framerate, ref LevelState levelState)
        {
            var state = levelState.EffectInstances.States[effectId];
            state.config.stopLocalTime = FrameUtils.ToTime(stopLocalFrame, framerate);
            levelState.EffectInstances.States[effectId] = state;
        }
    }
}
