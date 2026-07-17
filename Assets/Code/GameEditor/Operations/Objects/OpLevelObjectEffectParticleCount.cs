using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models.Objects;

namespace BH.GameEditor.Operations.Objects
{
    public class OpLevelObjectEffectParticleCount : EditObjectOperation<uint, EffectObject>
    {
        public override string OperationNameKey => "op_level_object_effect_particle_count";

        public override bool ActiveLevel => true;
        protected override uint GetValue(EffectObject obj) => obj.Core.ParticleCount;
        protected override void SetValue(EffectObject obj, uint value) => obj.Core.ParticleCount = value;

        public override bool ActiveState => true;
        protected override uint GetValue(ref LevelState levelState)
            => levelState.EffectInstances.EffectCoreStates[ObjectId].particleCount;
        protected override void SetValue(ref LevelState levelState, uint value)
        {
            var state = levelState.EffectInstances.EffectCoreStates[ObjectId];
            state.particleCount = value;
            levelState.EffectInstances.EffectCoreStates[ObjectId] = state;
        }
    }
}
