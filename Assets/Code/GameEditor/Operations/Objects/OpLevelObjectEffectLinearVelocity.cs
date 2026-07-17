using BH.Core;
using BH.Core.Extensions;
using BH.Core.Models.States;
using BH.GameEditor.Base;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Objects;

namespace BH.GameEditor.Operations.Objects
{
    public class OpLevelObjectEffectLinearVelocity : EditObjectOperation<IVector2, EffectObject>
    {
        public override string OperationNameKey => "op_level_object_effect_linear_velocity";

        public override bool ActiveLevel => true;
        protected override IVector2 GetValue(EffectObject obj) => obj.Forces.LinearVelocity;
        protected override void SetValue(EffectObject obj, IVector2 value) => obj.Forces.LinearVelocity = value;

        public override bool ActiveState => true;
        protected override IVector2 GetValue(ref LevelState levelState)
            => levelState.EffectInstances.EffectForcesStates[ObjectId].linearVelocity.ToIVector2();
        protected override void SetValue(ref LevelState levelState, IVector2 value)
        {
            var state = levelState.EffectInstances.EffectForcesStates[ObjectId];
            state.linearVelocity = new Vector2State(value);
            levelState.EffectInstances.EffectForcesStates[ObjectId] = state;
        }
    }
}
