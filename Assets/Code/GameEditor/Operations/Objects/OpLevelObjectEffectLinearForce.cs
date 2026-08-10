using BH.Core;
using BH.Core.Extensions;
using BH.Core.Models.States;
using BH.GameEditor.Base;
using BH.SDK.Models.Data;
using BH.SDK.Models.Interfaces.Values;

namespace BH.GameEditor.Operations.Objects
{
    public class OpLevelObjectEffectLinearForce : EditEffectResourceOperation<IVector2>
    {
        public override string OperationNameKey => "op_level_object_effect_linear_force";

        public override bool ActiveLevel => true;
        protected override IVector2 GetValue(EffectData effectData) => effectData.Forces.LinearForce;
        protected override void SetValue(EffectData effectData, IVector2 value) => effectData.Forces.LinearForce = value;

        public override bool ActiveState => true;
        protected override IVector2 GetValue(ref LevelState levelState)
            => levelState.EffectInstances.States[EffectId].forces.linearForce.ToIVector2();
        protected override void SetValue(ref LevelState levelState, IVector2 value)
        {
            var state = levelState.EffectInstances.States[EffectId];
            state.forces.linearForce = new Vector2State(value);
            levelState.EffectInstances.SetState(EffectId, state);
        }
    }
}
