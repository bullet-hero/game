using BH.Core;
using BH.Core.Extensions;
using BH.Core.Models.States;
using BH.GameEditor.Base;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Objects;

namespace BH.GameEditor.Operations.Objects
{
    public class OpLevelObjectEffectOrbitalVelocity : EditObjectOperation<IVector3, EffectObject>
    {
        public override string OperationNameKey => "op_level_object_effect_orbital_velocity";

        public override bool ActiveLevel => true;
        protected override IVector3 GetValue(EffectObject obj) => obj.Forces.OrbitalVelocity;
        protected override void SetValue(EffectObject obj, IVector3 value) => obj.Forces.OrbitalVelocity = value;

        public override bool ActiveState => true;
        protected override IVector3 GetValue(ref LevelState levelState)
            => levelState.EffectInstances.EffectForcesStates[ObjectId].orbitalVelocity.ToIVector3();
        protected override void SetValue(ref LevelState levelState, IVector3 value)
        {
            var state = levelState.EffectInstances.EffectForcesStates[ObjectId];
            state.orbitalVelocity = new Vector3State(value);
            levelState.EffectInstances.EffectForcesStates[ObjectId] = state;
        }
    }
}
