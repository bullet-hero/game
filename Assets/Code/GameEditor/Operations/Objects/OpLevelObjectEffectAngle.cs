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
    public class OpLevelObjectEffectAngle : EditEffectResourceOperation<IEffectAngle>
    {
        public override string OperationNameKey => "op_level_object_effect_angle";

        public override bool ActiveLevel => true;
        protected override IEffectAngle GetValue(EffectData effectData) => effectData.Angle;
        protected override void SetValue(EffectData effectData, IEffectAngle value) => effectData.Angle = value;

        public override bool ActiveState => true;
        protected override IEffectAngle GetValue(ref LevelState levelState)
        {
            levelState.Curves.TryGet(EffectId, out var curves);
            return levelState.EffectInstances.States[EffectId].angle.ToIEffectAngle(curves.AngleValue);
        }

        // Curves live in LevelState's CurvesGroup, not in EffectState (see that class), so a state write
        // is two writes: the type/ranges here, the curve there, and the state's curvesHash restamped
        // so EffectInstancesGroup's content-hashed version notices the edit. Missing the hash makes
        // the graph go on playing the old curve until the object leaves and re-enters the frame.
        protected override void SetValue(ref LevelState levelState, IEffectAngle value)
        {
            levelState.Curves.SetAngleCurve(EffectId, CurvesGroup.ExtractAngle(value));

            var state = levelState.EffectInstances.States[EffectId];
            state.angle = new EffectAngleState(value);
            state.curvesHash = levelState.Curves.GetContentHash(EffectId);
            levelState.EffectInstances.SetState(EffectId, state);
        }
    }
}
