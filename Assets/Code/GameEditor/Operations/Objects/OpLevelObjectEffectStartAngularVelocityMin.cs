using BH.Core;
using BH.Core.Extensions;
using BH.Core.Models.States;
using BH.GameEditor.Base;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Objects;

namespace BH.GameEditor.Operations.Objects
{
    public class OpLevelObjectEffectStartAngularVelocityMin : EditObjectOperation<IFloat, EffectObject>
    {
        public override string OperationNameKey => "op_level_object_effect_start_angular_velocity_min";

        public override bool ActiveLevel => true;
        protected override IFloat GetValue(EffectObject obj) => obj.Forces.StartAngularVelocityMin;
        protected override void SetValue(EffectObject obj, IFloat value) => obj.Forces.StartAngularVelocityMin = value;

        public override bool ActiveState => true;
        protected override IFloat GetValue(ref LevelState levelState)
            => levelState.EffectInstances.EffectForcesStates[ObjectId].startAngularVelocityMin.ToIFloat();
        protected override void SetValue(ref LevelState levelState, IFloat value)
        {
            var state = levelState.EffectInstances.EffectForcesStates[ObjectId];
            state.startAngularVelocityMin = new FloatState(value);
            levelState.EffectInstances.EffectForcesStates[ObjectId] = state;
        }
    }
}
