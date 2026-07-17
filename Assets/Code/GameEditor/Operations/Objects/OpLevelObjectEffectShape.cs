using BH.Core;
using BH.Core.Extensions;
using BH.Core.Models.States;
using BH.GameEditor.Base;
using BH.SDK.Models.Interfaces.Effects;
using BH.SDK.Models.Objects;

namespace BH.GameEditor.Operations.Objects
{
    // Whole IEffectShape (incl. its nested Spread) applied atomically as one undo step - the
    // shape's own leaf fields only mean something together with its current variant, same
    // reasoning as OpLevelObjectAlignment combining Horizontal+Vertical.
    public class OpLevelObjectEffectShape : EditObjectOperation<IEffectShape, EffectObject>
    {
        public override string OperationNameKey => "op_level_object_effect_shape";

        public override bool ActiveLevel => true;
        protected override IEffectShape GetValue(EffectObject obj) => obj.EffectShape;
        protected override void SetValue(EffectObject obj, IEffectShape value) => obj.EffectShape = value;

        public override bool ActiveState => true;
        protected override IEffectShape GetValue(ref LevelState levelState)
            => levelState.EffectInstances.EffectShapeStates[ObjectId].ToIEffectShape();
        protected override void SetValue(ref LevelState levelState, IEffectShape value)
            => levelState.EffectInstances.EffectShapeStates[ObjectId] = new EffectShapeState(value);
    }
}
