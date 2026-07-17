using BH.Core;
using BH.Core.Extensions;
using BH.Core.Models.States;
using BH.GameEditor.Base;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Objects;

namespace BH.GameEditor.Operations.Objects
{
    public class OpLevelObjectEffectStartGravityMax : EditObjectOperation<IFloat, EffectObject>
    {
        public override string OperationNameKey => "op_level_object_effect_start_gravity_max";

        public override bool ActiveLevel => true;
        protected override IFloat GetValue(EffectObject obj) => obj.Forces.StartGravityMax;
        protected override void SetValue(EffectObject obj, IFloat value) => obj.Forces.StartGravityMax = value;

        public override bool ActiveState => true;
        protected override IFloat GetValue(ref LevelState levelState)
            => levelState.EffectInstances.EffectForcesStates[ObjectId].startGravityMax.ToIFloat();
        protected override void SetValue(ref LevelState levelState, IFloat value)
        {
            var state = levelState.EffectInstances.EffectForcesStates[ObjectId];
            state.startGravityMax = new FloatState(value);
            levelState.EffectInstances.EffectForcesStates[ObjectId] = state;
        }
    }
}
