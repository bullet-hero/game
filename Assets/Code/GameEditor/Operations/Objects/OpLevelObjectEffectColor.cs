using BH.Core;
using BH.Core.Extensions;
using BH.Core.Models.States;
using BH.Core.Services;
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
        {
            StateBuilder.Curves.TryGet(EffectId, out var curves);
            return levelState.EffectInstances.States[EffectId].color.ToIEffectColor(curves.ColorValue);
        }

        // Curves live in EffectCurveRegistry, not in EffectState (see that class), so a state write
        // is two writes: the type/ranges here, the curve there, and the state's curvesHash restamped
        // so EffectInstancesGroup's content-hashed version notices the edit. Missing the hash makes
        // the graph go on playing the old curve until the object leaves and re-enters the frame.
        protected override void SetValue(ref LevelState levelState, IEffectColor value)
        {
            StateBuilder.Curves.SetColorGradient(EffectId, EffectCurveRegistry.ExtractColor(value));

            var state = levelState.EffectInstances.States[EffectId];
            state.color = new EffectColorState(value);
            state.curvesHash = StateBuilder.Curves.GetContentHash(EffectId);
            levelState.EffectInstances.SetState(EffectId, state);
        }
    }
}
