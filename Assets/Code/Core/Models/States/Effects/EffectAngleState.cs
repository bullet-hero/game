using System;
using BH.SDK.Models.Effects;
using BH.SDK.Models.Enum.Effects;
using BH.SDK.Models.Interfaces.Effects;
using BH.SDK.Rules;
using NaughtyAttributes;
using Unity.Mathematics;
using UnityEngine.Serialization;

namespace BH.Core.Models.States
{
    [Serializable]
    public struct EffectAngleState
    {
        [AllowNesting, EnableIf(nameof(ShowCurve))]
        [FormerlySerializedAs("Curve")]
        public CurveState curve;
        
        [AllowNesting, EnableIf(nameof(ShowSpeedRange))]
        [FormerlySerializedAs("SpeedRange")]
        public Vector2State speedRange;
        
        [AllowNesting, EnableIf(nameof(ShowAngleA))]
        [FormerlySerializedAs("AngleA")]
        public FloatState angleA;
        
        [AllowNesting, EnableIf(nameof(ShowAngleB))]
        [FormerlySerializedAs("AngleB")]
        public FloatState angleB;
        
        [FormerlySerializedAs("Type")]
        public EffectAngleType type;
        
        private bool IsValue => type == EffectAngleType.Value;
        private bool IsCurvesOverLife => type == EffectAngleType.CurvesOverLife;
        private bool IsCurvesBySpeed => type == EffectAngleType.CurvesBySpeed;
        private bool IsRandomUniform => type == EffectAngleType.RandomUniform;
        private bool IsRandomPerComponent => type == EffectAngleType.RandomPerComponent;
        
        private bool ShowCurve => IsCurvesOverLife || IsCurvesBySpeed;
        private bool ShowSpeedRange => IsCurvesBySpeed;
        private bool ShowAngleA => IsValue || IsRandomUniform || IsRandomPerComponent;
        private bool ShowAngleB => IsRandomUniform || IsRandomPerComponent;
        
        public static readonly EffectAngleState Default = new()
        {
            curve = CurveState.Default,
            speedRange = new Vector2State(new float2(
                EffectRules.Angle.BySpeedRange_X_Default,
                EffectRules.Angle.BySpeedRange_Y_Default)),
            angleA = new FloatState(EffectRules.Angle.A_Default),
            angleB = new FloatState(EffectRules.Angle.B_Default),
            type = EffectRules.Angle.Type_Default,
        };
        
        public EffectAngleState(IEffectAngle value)
        {
            type = value.GetModelType();

            switch (type)
            {
                case EffectAngleType.Value:
                    var valueValue = (EffectAngleValue)value;
                    curve = CurveState.Default;
                    speedRange = Vector2State.Default;
                    angleA = new FloatState(valueValue.Angle);
                    angleB = FloatState.Default;
                    break;
                case EffectAngleType.CurvesOverLife:
                    var lifeValue = (EffectAngleCurvesOverLife)value;
                    curve = new CurveState(lifeValue.Curve);
                    speedRange = Vector2State.Default;
                    angleA = FloatState.Default;
                    angleB = FloatState.Default;
                    break;
                case EffectAngleType.CurvesBySpeed:
                    var speedValue = (EffectAngleCurvesBySpeed)value;
                    curve = new CurveState(speedValue.Curve);
                    speedRange = new Vector2State(speedValue.SpeedRange);
                    angleA = FloatState.Default;
                    angleB = FloatState.Default;
                    break;
                case EffectAngleType.RandomUniform:
                    var randomUniformValue = (EffectAngleRandomUniform)value;
                    curve = CurveState.Default;
                    speedRange = Vector2State.Default;
                    angleA = new FloatState(randomUniformValue.AngleA);
                    angleB = new FloatState(randomUniformValue.AngleB);
                    break;
                case EffectAngleType.RandomPerComponent:
                    var randomPerComponentValue = (EffectAngleRandomPerComponent)value;
                    curve = CurveState.Default;
                    speedRange = Vector2State.Default;
                    angleA = new FloatState(randomPerComponentValue.AngleA);
                    angleB = new FloatState(randomPerComponentValue.AngleB);
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
        public EffectAngleState(FloatState value)
        {
            curve = CurveState.Default;
            speedRange = Vector2State.Default;
            angleA = value;
            angleB = FloatState.Default;
            type = EffectAngleType.Value;
        }
    }
}