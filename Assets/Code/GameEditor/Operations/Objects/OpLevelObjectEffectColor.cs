using BH.Core;
using BH.Core.Models.Groups;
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
            levelState.Curves.TryGet(EffectId, out var curves);
            return levelState.EffectInstances.States[EffectId].color.ToIEffectColor(curves.ColorValue);
        }

        // Curves live in LevelState's CurvesGroup, not EffectState: a state write is two (type/ranges here,
        // the curve there) and the curvesHash is restamped so EffectInstancesGroup's versioning notices the
        // edit.
        protected override void SetValue(ref LevelState levelState, IEffectColor value)
        {
            levelState.Curves.SetColorGradient(EffectId, CurvesGroup.ExtractColor(value));

            var state = levelState.EffectInstances.States[EffectId];
            state.color = new EffectColorState(value);
            state.curvesHash = levelState.Curves.GetContentHash(EffectId);
            levelState.EffectInstances.SetState(EffectId, state);
        }
    }
}
