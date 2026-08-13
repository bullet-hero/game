using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models.Data;
using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Operations.Objects
{
    // Unlike OpLevelObjectEffectTextureResourceId, this needs no companion lookup: a texture caches
    // its atlas rect on the state, while a shape resolves to a Mesh through ShapeMeshRegistry at
    // push time, so the id is the whole edit.
    public class OpLevelObjectEffectParticleShapeId : EditEffectResourceOperation<ShapeId>
    {
        public override string OperationNameKey => "op_level_object_effect_particle_shape_id";

        public override bool ActiveLevel => true;
        protected override ShapeId GetValue(EffectData effectData) => effectData.Core.ParticleShapeId;
        protected override void SetValue(EffectData effectData, ShapeId value) => effectData.Core.ParticleShapeId = value;

        public override bool ActiveState => true;
        protected override ShapeId GetValue(ref LevelState levelState)
            => levelState.EffectInstances.States[EffectId].core.particleShapeId;
        protected override void SetValue(ref LevelState levelState, ShapeId value)
        {
            var state = levelState.EffectInstances.States[EffectId];
            state.core.particleShapeId = value;
            levelState.EffectInstances.SetState(EffectId, state);
        }
    }
}
