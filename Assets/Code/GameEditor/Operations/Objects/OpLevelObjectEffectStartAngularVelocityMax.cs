using BH.Core;
using BH.Core.Extensions;
using BH.Core.Models.States;
using BH.GameEditor.Base;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Objects;

namespace BH.GameEditor.Operations.Objects
{
    public class OpLevelObjectEffectStartAngularVelocityMax : EditObjectOperation<IFloat, EffectObject>
    {
        public override string OperationNameKey => "op_level_object_effect_start_angular_velocity_max";

        public override bool ActiveLevel => true;
        protected override IFloat GetValue(EffectObject obj) => obj.Forces.StartAngularVelocityMax;
        protected override void SetValue(EffectObject obj, IFloat value) => obj.Forces.StartAngularVelocityMax = value;

        public override bool ActiveState => true;
        protected override IFloat GetValue(ref LevelState levelState)
            => levelState.EffectInstances.EffectForcesStates[ObjectId].startAngularVelocityMax.ToIFloat();
        protected override void SetValue(ref LevelState levelState, IFloat value)
        {
            var state = levelState.EffectInstances.EffectForcesStates[ObjectId];
            state.startAngularVelocityMax = new FloatState(value);
            levelState.EffectInstances.EffectForcesStates[ObjectId] = state;
        }
    }
}
