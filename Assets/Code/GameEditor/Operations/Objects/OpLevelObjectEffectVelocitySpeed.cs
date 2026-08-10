using BH.Core;
using BH.Core.Extensions;
using BH.Core.Models.States;
using BH.GameEditor.Base;
using BH.SDK.Models.Data;
using BH.SDK.Models.Interfaces.Values;

namespace BH.GameEditor.Operations.Objects
{
    public class OpLevelObjectEffectVelocitySpeed : EditEffectResourceOperation<IFloat>
    {
        public override string OperationNameKey => "op_level_object_effect_velocity_speed";

        public override bool ActiveLevel => true;
        protected override IFloat GetValue(EffectData effectData) => effectData.Forces.VelocitySpeed;
        protected override void SetValue(EffectData effectData, IFloat value) => effectData.Forces.VelocitySpeed = value;

        public override bool ActiveState => true;
        protected override IFloat GetValue(ref LevelState levelState)
            => levelState.EffectInstances.States[EffectId].forces.velocitySpeed.ToIFloat();
        protected override void SetValue(ref LevelState levelState, IFloat value)
        {
            var state = levelState.EffectInstances.States[EffectId];
            state.forces.velocitySpeed = new FloatState(value);
            levelState.EffectInstances.SetState(EffectId, state);
        }
    }
}
