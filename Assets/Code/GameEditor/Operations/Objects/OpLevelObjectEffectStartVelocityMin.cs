using BH.Core;
using BH.Core.Extensions;
using BH.Core.Models.States;
using BH.GameEditor.Base;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Objects;

namespace BH.GameEditor.Operations.Objects
{
    public class OpLevelObjectEffectStartVelocityMin : EditObjectOperation<IVector2, EffectObject>
    {
        public override string OperationNameKey => "op_level_object_effect_start_velocity_min";

        public override bool ActiveLevel => true;
        protected override IVector2 GetValue(EffectObject obj) => obj.Forces.StartVelocityMin;
        protected override void SetValue(EffectObject obj, IVector2 value) => obj.Forces.StartVelocityMin = value;

        public override bool ActiveState => true;
        protected override IVector2 GetValue(ref LevelState levelState)
            => levelState.EffectInstances.EffectForcesStates[ObjectId].startVelocityMin.ToIVector2();
        protected override void SetValue(ref LevelState levelState, IVector2 value)
        {
            var state = levelState.EffectInstances.EffectForcesStates[ObjectId];
            state.startVelocityMin = new Vector2State(value);
            levelState.EffectInstances.EffectForcesStates[ObjectId] = state;
        }
    }
}
