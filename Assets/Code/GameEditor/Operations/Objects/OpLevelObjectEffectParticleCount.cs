using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models.Data;

namespace BH.GameEditor.Operations.Objects
{
    public class OpLevelObjectEffectParticleCount : EditEffectResourceOperation<uint>
    {
        public override string OperationNameKey => "op_level_object_effect_particle_count";

        public override bool ActiveLevel => true;
        protected override uint GetValue(EffectData effectData) => effectData.Core.ParticleCount;
        protected override void SetValue(EffectData effectData, uint value) => effectData.Core.ParticleCount = value;

        public override bool ActiveState => true;
        protected override uint GetValue(ref LevelState levelState)
            => levelState.EffectInstances.States[EffectId].core.particleCount;
        protected override void SetValue(ref LevelState levelState, uint value)
        {
            var state = levelState.EffectInstances.States[EffectId];
            state.core.particleCount = value;
            levelState.EffectInstances.SetState(EffectId, state);
        }
    }
}
