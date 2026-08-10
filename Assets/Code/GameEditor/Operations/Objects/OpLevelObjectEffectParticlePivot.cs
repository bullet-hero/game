using BH.Core;
using BH.Core.Extensions;
using BH.Core.Models.States;
using BH.GameEditor.Base;
using BH.SDK.Models.Data;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Values;

namespace BH.GameEditor.Operations.Objects
{
    public class OpLevelObjectEffectParticlePivot : EditEffectResourceOperation<IVector2>
    {
        public override string OperationNameKey => "op_level_object_effect_particle_pivot";

        public override bool ActiveLevel => true;
        protected override IVector2 GetValue(EffectData effectData) => effectData.Core.ParticlePivot.Value;
        protected override void SetValue(EffectData effectData, IVector2 value) => effectData.Core.ParticlePivot = new Alignment(value);

        public override bool ActiveState => true;
        protected override IVector2 GetValue(ref LevelState levelState)
            => levelState.EffectInstances.States[EffectId].core.particlePivot.ToIVector2();
        protected override void SetValue(ref LevelState levelState, IVector2 value)
        {
            var state = levelState.EffectInstances.States[EffectId];
            state.core.particlePivot = new AlignmentState(value);
            levelState.EffectInstances.SetState(EffectId, state);
        }
    }
}
