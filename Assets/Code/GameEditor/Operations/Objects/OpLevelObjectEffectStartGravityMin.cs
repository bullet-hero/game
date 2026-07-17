using BH.Core;
using BH.Core.Extensions;
using BH.Core.Models.States;
using BH.GameEditor.Base;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Objects;

namespace BH.GameEditor.Operations.Objects
{
    public class OpLevelObjectEffectStartGravityMin : EditObjectOperation<IFloat, EffectObject>
    {
        public override string OperationNameKey => "op_level_object_effect_start_gravity_min";

        public override bool ActiveLevel => true;
        protected override IFloat GetValue(EffectObject obj) => obj.Forces.StartGravityMin;
        protected override void SetValue(EffectObject obj, IFloat value) => obj.Forces.StartGravityMin = value;

        public override bool ActiveState => true;
        protected override IFloat GetValue(ref LevelState levelState)
            => levelState.EffectInstances.EffectForcesStates[ObjectId].startGravityMin.ToIFloat();
        protected override void SetValue(ref LevelState levelState, IFloat value)
        {
            var state = levelState.EffectInstances.EffectForcesStates[ObjectId];
            state.startGravityMin = new FloatState(value);
            levelState.EffectInstances.EffectForcesStates[ObjectId] = state;
        }
    }
}
