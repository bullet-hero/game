using BH.Core;
using BH.Core.Extensions;
using BH.Core.Models.States;
using BH.GameEditor.Base;
using BH.SDK.Models.Data;
using BH.SDK.Models.Interfaces.Values;

namespace BH.GameEditor.Operations.Objects
{
    public class OpLevelObjectEffectStartGravityMax : EditEffectResourceOperation<IFloat>
    {
        public override string OperationNameKey => "op_level_object_effect_start_gravity_max";

        public override bool ActiveLevel => true;
        protected override IFloat GetValue(EffectData effectData) => effectData.Forces.StartGravityMax;
        protected override void SetValue(EffectData effectData, IFloat value) => effectData.Forces.StartGravityMax = value;

        public override bool ActiveState => true;
        protected override IFloat GetValue(ref LevelState levelState)
            => levelState.EffectInstances.States[EffectId].forces.startGravityMax.ToIFloat();
        protected override void SetValue(ref LevelState levelState, IFloat value)
        {
            var state = levelState.EffectInstances.States[EffectId];
            state.forces.startGravityMax = new FloatState(value);
            levelState.EffectInstances.SetState(EffectId, state);
        }
    }
}
