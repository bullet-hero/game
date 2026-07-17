using BH.Core;
using BH.Core.Extensions;
using BH.Core.Models.States;
using BH.GameEditor.Base;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Objects;

namespace BH.GameEditor.Operations.Objects
{
    public class OpLevelObjectEffectOrbitalCenterOffset : EditObjectOperation<IVector3, EffectObject>
    {
        public override string OperationNameKey => "op_level_object_effect_orbital_center_offset";

        public override bool ActiveLevel => true;
        protected override IVector3 GetValue(EffectObject obj) => obj.Forces.OrbitalCenterOffset;
        protected override void SetValue(EffectObject obj, IVector3 value) => obj.Forces.OrbitalCenterOffset = value;

        public override bool ActiveState => true;
        protected override IVector3 GetValue(ref LevelState levelState)
            => levelState.EffectInstances.EffectForcesStates[ObjectId].orbitalCenterOffset.ToIVector3();
        protected override void SetValue(ref LevelState levelState, IVector3 value)
        {
            var state = levelState.EffectInstances.EffectForcesStates[ObjectId];
            state.orbitalCenterOffset = new Vector3State(value);
            levelState.EffectInstances.EffectForcesStates[ObjectId] = state;
        }
    }
}
