using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models.Data;

namespace BH.GameEditor.Operations.Objects
{
    public class OpLevelObjectEffectHasStopLocalFrame : EditEffectResourceOperation<bool>
    {
        public override string OperationNameKey => "op_level_object_effect_has_stop_local_frame";

        public override bool ActiveLevel => true;
        protected override bool GetValue(EffectData effectData) => effectData.HasStopLocalFrame;
        protected override void SetValue(EffectData effectData, bool value) => effectData.HasStopLocalFrame = value;

        public override bool ActiveState => true;
        protected override bool GetValue(ref LevelState levelState)
            => levelState.EffectInstances.States[EffectId].config.hasStopLocalTime;
        protected override void SetValue(ref LevelState levelState, bool value)
        {
            var state = levelState.EffectInstances.States[EffectId];
            state.config.hasStopLocalTime = value;
            levelState.EffectInstances.SetState(EffectId, state);
        }
    }
}
