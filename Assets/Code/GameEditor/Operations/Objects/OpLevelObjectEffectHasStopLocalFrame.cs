using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models.Objects;

namespace BH.GameEditor.Operations.Objects
{
    public class OpLevelObjectEffectHasStopLocalFrame : EditObjectOperation<bool, EffectObject>
    {
        public override string OperationNameKey => "op_level_object_effect_has_stop_local_frame";

        public override bool ActiveLevel => true;
        protected override bool GetValue(EffectObject obj) => obj.HasStopLocalFrame;
        protected override void SetValue(EffectObject obj, bool value) => obj.HasStopLocalFrame = value;

        public override bool ActiveState => true;
        protected override bool GetValue(ref LevelState levelState)
            => levelState.EffectInstances.EffectConfigStates[ObjectId].hasStopLocalTime;
        protected override void SetValue(ref LevelState levelState, bool value)
        {
            var state = levelState.EffectInstances.EffectConfigStates[ObjectId];
            state.hasStopLocalTime = value;
            levelState.EffectInstances.EffectConfigStates[ObjectId] = state;
        }
    }
}
