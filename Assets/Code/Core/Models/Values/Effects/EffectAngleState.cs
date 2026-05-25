using System;
using BH.SDK.Models.Effects;
using BH.SDK.Models.Enum.Effects;
using BH.SDK.Models.Interfaces.Effects;

namespace BH.Core.Models.Values.Effects
{
    public struct EffectAngleState
    {
        public CurveState Curve;
        public Vector2State SpeedRange;
        public FloatState AngleA;
        public FloatState AngleB;
        public EffectAngleType Type;
        
        public EffectAngleState(IEffectAngle value)
        {
            Type = value.GetModelType();

            switch (Type)
            {
                case EffectAngleType.Value:
                    var valueValue = (EffectAngleValue)value;
                    Curve = CurveState.Default;
                    SpeedRange = Vector2State.Default;
                    AngleA = new FloatState(valueValue.Angle);
                    AngleB = FloatState.Default;
                    break;
                case EffectAngleType.CurvesOverLife:
                    var lifeValue = (EffectAngleCurvesOverLife)value;
                    Curve = new CurveState(lifeValue.Curve);
                    SpeedRange = Vector2State.Default;
                    AngleA = FloatState.Default;
                    AngleB = FloatState.Default;
                    break;
                case EffectAngleType.CurvesBySpeed:
                    var speedValue = (EffectAngleCurvesBySpeed)value;
                    Curve = new CurveState(speedValue.Curve);
                    SpeedRange = new Vector2State(speedValue.SpeedRange);
                    AngleA = FloatState.Default;
                    AngleB = FloatState.Default;
                    break;
                case EffectAngleType.RandomUniform:
                    var randomUniformValue = (EffectAngleRandomUniform)value;
                    Curve = CurveState.Default;
                    SpeedRange = Vector2State.Default;
                    AngleA = new FloatState(randomUniformValue.AngleA);
                    AngleB = new FloatState(randomUniformValue.AngleB);
                    break;
                case EffectAngleType.RandomPerComponent:
                    var randomPerComponentValue = (EffectAngleRandomPerComponent)value;
                    Curve = CurveState.Default;
                    SpeedRange = Vector2State.Default;
                    AngleA = new FloatState(randomPerComponentValue.AngleA);
                    AngleB = new FloatState(randomPerComponentValue.AngleB);
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
    }
}