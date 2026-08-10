using BH.Core;
using BH.Core.Extensions;
using BH.Core.Models.States;
using BH.GameEditor.Base;
using BH.SDK.Models.Data;
using BH.SDK.Models.Interfaces.Effects;

namespace BH.GameEditor.Operations.Objects
{
    // Whole IEffectShape (incl. its nested Spread) applied atomically as one undo step - the
    // shape's own leaf fields only mean something together with its current variant, same
    // reasoning as OpLevelObjectAlignment combining Horizontal+Vertical.
    public class OpLevelObjectEffectShape : EditEffectResourceOperation<IEffectShape>
    {
        public override string OperationNameKey => "op_level_object_effect_shape";

        public override bool ActiveLevel => true;
        protected override IEffectShape GetValue(EffectData effectData) => effectData.Shape;
        protected override void SetValue(EffectData effectData, IEffectShape value) => effectData.Shape = value;

        public override bool ActiveState => true;
        protected override IEffectShape GetValue(ref LevelState levelState)
            => levelState.EffectInstances.States[EffectId].shape.ToIEffectShape();
        protected override void SetValue(ref LevelState levelState, IEffectShape value)
        {
            var state = levelState.EffectInstances.States[EffectId];
            state.shape = new EffectShapeState(value);
            levelState.EffectInstances.SetState(EffectId, state);
        }
    }
}
