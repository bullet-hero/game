using BH.Core;
using BH.Core.Extensions;
using BH.Core.Models.States;
using BH.GameEditor.Base;
using BH.SDK.Models.Data;
using BH.SDK.Models.Interfaces.Effects;

namespace BH.GameEditor.Operations.Objects
{
    public class OpLevelObjectEffectAngle : EditEffectResourceOperation<IEffectAngle>
    {
        public override string OperationNameKey => "op_level_object_effect_angle";

        public override bool ActiveLevel => true;
        protected override IEffectAngle GetValue(EffectData effectData) => effectData.Angle;
        protected override void SetValue(EffectData effectData, IEffectAngle value) => effectData.Angle = value;

        public override bool ActiveState => true;
        protected override IEffectAngle GetValue(ref LevelState levelState)
            => levelState.EffectInstances.States[EffectId].angle.ToIEffectAngle();
        protected override void SetValue(ref LevelState levelState, IEffectAngle value)
        {
            var state = levelState.EffectInstances.States[EffectId];
            state.angle = new EffectAngleState(value);
            levelState.EffectInstances.SetState(EffectId, state);
        }
    }
}
