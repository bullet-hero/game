using BH.Core;
using BH.Core.Extensions;
using BH.Core.Models.States;
using BH.GameEditor.Base;
using BH.SDK.Models.Data;
using BH.SDK.Models.Interfaces.Effects;

namespace BH.GameEditor.Operations.Objects
{
    public class OpLevelObjectEffectScale : EditEffectResourceOperation<IEffectScale>
    {
        public override string OperationNameKey => "op_level_object_effect_scale";

        public override bool ActiveLevel => true;
        protected override IEffectScale GetValue(EffectData effectData) => effectData.Scale;
        protected override void SetValue(EffectData effectData, IEffectScale value) => effectData.Scale = value;

        public override bool ActiveState => true;
        protected override IEffectScale GetValue(ref LevelState levelState)
            => levelState.EffectInstances.States[EffectId].scale.ToIEffectScale();
        protected override void SetValue(ref LevelState levelState, IEffectScale value)
        {
            var state = levelState.EffectInstances.States[EffectId];
            state.scale = new EffectScaleState(value);
            levelState.EffectInstances.SetState(EffectId, state);
        }
    }
}
