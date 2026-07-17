using BH.Core;
using BH.Core.Extensions;
using BH.Core.Models.States;
using BH.GameEditor.Base;
using BH.SDK.Models.Interfaces.Effects;
using BH.SDK.Models.Objects;

namespace BH.GameEditor.Operations.Objects
{
    public class OpLevelObjectEffectColor : EditObjectOperation<IEffectColor, EffectObject>
    {
        public override string OperationNameKey => "op_level_object_effect_color";

        public override bool ActiveLevel => true;
        protected override IEffectColor GetValue(EffectObject obj) => obj.EffectColor;
        protected override void SetValue(EffectObject obj, IEffectColor value) => obj.EffectColor = value;

        public override bool ActiveState => true;
        protected override IEffectColor GetValue(ref LevelState levelState)
            => levelState.EffectInstances.EffectColorStates[ObjectId].ToIEffectColor();
        protected override void SetValue(ref LevelState levelState, IEffectColor value)
            => levelState.EffectInstances.EffectColorStates[ObjectId] = new EffectColorState(value);
    }
}
