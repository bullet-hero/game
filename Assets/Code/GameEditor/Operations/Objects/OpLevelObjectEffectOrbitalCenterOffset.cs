using BH.Core;
using BH.Core.Extensions;
using BH.Core.Models.States;
using BH.GameEditor.Base;
using BH.SDK.Models.Data;
using BH.SDK.Models.Interfaces.Values;

namespace BH.GameEditor.Operations.Objects
{
    public class OpLevelObjectEffectOrbitalCenterOffset : EditEffectResourceOperation<IVector3>
    {
        public override string OperationNameKey => "op_level_object_effect_orbital_center_offset";

        public override bool ActiveLevel => true;
        protected override IVector3 GetValue(EffectData effectData) => effectData.Forces.OrbitalCenterOffset;
        protected override void SetValue(EffectData effectData, IVector3 value) => effectData.Forces.OrbitalCenterOffset = value;

        public override bool ActiveState => true;
        protected override IVector3 GetValue(ref LevelState levelState)
            => levelState.EffectInstances.States[EffectId].forces.orbitalCenterOffset.ToIVector3();
        protected override void SetValue(ref LevelState levelState, IVector3 value)
        {
            var state = levelState.EffectInstances.States[EffectId];
            state.forces.orbitalCenterOffset = new Vector3State(value);
            levelState.EffectInstances.SetState(EffectId, state);
        }
    }
}
