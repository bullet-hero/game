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
    public class OpLevelObjectEffectScale : EditEffectResourceOperation<IEffectScale>
    {
        public override string OperationNameKey => "op_level_object_effect_scale";

        public override bool ActiveLevel => true;
        protected override IEffectScale GetValue(EffectData effectData) => effectData.Scale;
        protected override void SetValue(EffectData effectData, IEffectScale value) => effectData.Scale = value;

        public override bool ActiveState => true;
        protected override IEffectScale GetValue(ref LevelState levelState)
        {
            levelState.Curves.TryGet(EffectId, out var curves);
            return levelState.EffectInstances.States[EffectId].scale
                .ToIEffectScale(curves.ScaleXValue, curves.ScaleYValue);
        }

        // Curves live in LevelState's CurvesGroup, not in EffectState (see that class), so a state write
        // is two writes: the type/ranges here, the curve there, and the state's curvesHash restamped
        // so EffectInstancesGroup's content-hashed version notices the edit. Missing the hash makes
        // the graph go on playing the old curve until the object leaves and re-enters the frame.
        protected override void SetValue(ref LevelState levelState, IEffectScale value)
        {
            CurvesGroup.ExtractScale(value, out var curveX, out var curveY);
            levelState.Curves.SetScaleCurves(EffectId, curveX, curveY);

            var state = levelState.EffectInstances.States[EffectId];
            state.scale = new EffectScaleState(value);
            state.curvesHash = levelState.Curves.GetContentHash(EffectId);
            levelState.EffectInstances.SetState(EffectId, state);
        }
    }
}
