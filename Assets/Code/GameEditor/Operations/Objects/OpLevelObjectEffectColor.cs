using BH.Core;
using BH.Core.Extensions;
using BH.Core.Models.States;
using BH.GameEditor.Base;
using BH.SDK.Models.Data;
using BH.SDK.Models.Interfaces.Effects;

namespace BH.GameEditor.Operations.Objects
{
    public class OpLevelObjectEffectColor : EditEffectResourceOperation<IEffectColor>
    {
        public override string OperationNameKey => "op_level_object_effect_color";

        public override bool ActiveLevel => true;
        protected override IEffectColor GetValue(EffectData effectData) => effectData.Color;
        protected override void SetValue(EffectData effectData, IEffectColor value) => effectData.Color = value;

        public override bool ActiveState => true;
        protected override IEffectColor GetValue(ref LevelState levelState)
            => levelState.EffectInstances.States[EffectId].color.ToIEffectColor();
        protected override void SetValue(ref LevelState levelState, IEffectColor value)
        {
            var state = levelState.EffectInstances.States[EffectId];
            state.color = new EffectColorState(value);
            levelState.EffectInstances.SetState(EffectId, state);
        }
    }
}
