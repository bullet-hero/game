using BH.Core;
using BH.Core.Extensions;
using BH.Core.Models.States;
using BH.GameEditor.Base;
using BH.SDK.Models.Interfaces.Effects;
using BH.SDK.Models.Objects;

namespace BH.GameEditor.Operations.Objects
{
    public class OpLevelObjectEffectAngle : EditObjectOperation<IEffectAngle, EffectObject>
    {
        public override string OperationNameKey => "op_level_object_effect_angle";

        public override bool ActiveLevel => true;
        protected override IEffectAngle GetValue(EffectObject obj) => obj.EffectAngle;
        protected override void SetValue(EffectObject obj, IEffectAngle value) => obj.EffectAngle = value;

        public override bool ActiveState => true;
        protected override IEffectAngle GetValue(ref LevelState levelState)
            => levelState.EffectInstances.EffectAngleStates[ObjectId].ToIEffectAngle();
        protected override void SetValue(ref LevelState levelState, IEffectAngle value)
            => levelState.EffectInstances.EffectAngleStates[ObjectId] = new EffectAngleState(value);
    }
}
