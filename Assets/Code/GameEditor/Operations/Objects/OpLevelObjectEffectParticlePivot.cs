using BH.Core;
using BH.Core.Extensions;
using BH.Core.Models.States;
using BH.GameEditor.Base;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Values;

namespace BH.GameEditor.Operations.Objects
{
    public class OpLevelObjectEffectParticlePivot : EditObjectOperation<IVector2, EffectObject>
    {
        public override string OperationNameKey => "op_level_object_effect_particle_pivot";

        public override bool ActiveLevel => true;
        protected override IVector2 GetValue(EffectObject obj) => obj.Core.ParticlePivot.Value;
        protected override void SetValue(EffectObject obj, IVector2 value) => obj.Core.ParticlePivot = new Alignment(value);

        public override bool ActiveState => true;
        protected override IVector2 GetValue(ref LevelState levelState)
            => levelState.EffectInstances.EffectCoreStates[ObjectId].particlePivot.ToIVector2();
        protected override void SetValue(ref LevelState levelState, IVector2 value)
        {
            var state = levelState.EffectInstances.EffectCoreStates[ObjectId];
            state.particlePivot = new Vector2State(value);
            levelState.EffectInstances.EffectCoreStates[ObjectId] = state;
        }
    }
}
