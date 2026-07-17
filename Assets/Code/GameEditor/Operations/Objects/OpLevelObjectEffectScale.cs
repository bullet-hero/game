using BH.Core;
using BH.Core.Extensions;
using BH.Core.Models.States;
using BH.GameEditor.Base;
using BH.SDK.Models.Interfaces.Effects;
using BH.SDK.Models.Objects;

namespace BH.GameEditor.Operations.Objects
{
    public class OpLevelObjectEffectScale : EditObjectOperation<IEffectScale, EffectObject>
    {
        public override string OperationNameKey => "op_level_object_effect_scale";

        public override bool ActiveLevel => true;
        protected override IEffectScale GetValue(EffectObject obj) => obj.EffectScale;
        protected override void SetValue(EffectObject obj, IEffectScale value) => obj.EffectScale = value;

        public override bool ActiveState => true;
        protected override IEffectScale GetValue(ref LevelState levelState)
            => levelState.EffectInstances.EffectScaleStates[ObjectId].ToIEffectScale();
        protected override void SetValue(ref LevelState levelState, IEffectScale value)
            => levelState.EffectInstances.EffectScaleStates[ObjectId] = new EffectScaleState(value);
    }
}
