using BH.Core;
using BH.Core.Extensions;
using BH.Core.Models.States;
using BH.GameEditor.Base;
using BH.SDK.Models.Data;
using BH.SDK.Models.Interfaces.Values;

namespace BH.GameEditor.Operations.Objects
{
    public class OpLevelObjectEffectStartAngularVelocityMin : EditEffectResourceOperation<IFloat>
    {
        public override string OperationNameKey => "op_level_object_effect_start_angular_velocity_min";

        public override bool ActiveLevel => true;
        protected override IFloat GetValue(EffectData effectData) => effectData.Forces.StartAngularVelocityMin;
        protected override void SetValue(EffectData effectData, IFloat value) => effectData.Forces.StartAngularVelocityMin = value;

        public override bool ActiveState => true;
        protected override IFloat GetValue(ref LevelState levelState)
            => levelState.EffectInstances.States[EffectId].forces.startAngularVelocityMin.ToIFloat();
        protected override void SetValue(ref LevelState levelState, IFloat value)
        {
            var state = levelState.EffectInstances.States[EffectId];
            state.forces.startAngularVelocityMin = new FloatState(value);
            levelState.EffectInstances.SetState(EffectId, state);
        }
    }
}
