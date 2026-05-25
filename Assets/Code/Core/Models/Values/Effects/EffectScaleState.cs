using System;
using BH.SDK.Models.Effects;
using BH.SDK.Models.Enum.Effects;
using BH.SDK.Models.Interfaces.Effects;

namespace BH.Core.Models.Values.Effects
{
    public struct EffectScaleState
    {
        public CurveState CurveX;
        public CurveState CurveY;
        public Vector2State ScaleA;
        public Vector2State ScaleB;
        public EffectScaleType Type;
        
        public EffectScaleState(IEffectScale value)
        {
            Type = value.GetModelType();

            switch (Type)
            {
                case EffectScaleType.Value:
                    var valueValue = (EffectScaleValue)value;
                    CurveX = CurveState.Default;
                    CurveY = CurveState.Default;
                    ScaleA = new Vector2State(valueValue.Scale);
                    ScaleB = Vector2State.Default;
                    break;
                case EffectScaleType.CurvesOverLife:
                    var lifeValue = (EffectScaleCurvesOverLife)value;
                    CurveX = new CurveState(lifeValue.CurveX);
                    CurveY = new CurveState(lifeValue.CurveY);
                    ScaleA = Vector2State.Default;
                    ScaleB = Vector2State.Default;
                    break;
                case EffectScaleType.CurvesBySpeed:
                    var speedValue = (EffectScaleCurvesBySpeed)value;
                    CurveX = new CurveState(speedValue.CurveX);
                    CurveY = new CurveState(speedValue.CurveY);
                    ScaleA = new Vector2State(speedValue.SpeedRange);
                    ScaleB = Vector2State.Default;
                    break;
                case EffectScaleType.RandomUniform:
                    var randomUniformValue = (EffectScaleRandomUniform)value;
                    CurveX = CurveState.Default;
                    CurveY = CurveState.Default;
                    ScaleA = new Vector2State(randomUniformValue.ScaleA);
                    ScaleB = new Vector2State(randomUniformValue.ScaleB);
                    break;
                case EffectScaleType.RandomPerComponent:
                    var randomPerComponentValue = (EffectScaleRandomPerComponent)value;
                    CurveX = CurveState.Default;
                    CurveY = CurveState.Default;
                    ScaleA = new Vector2State(randomPerComponentValue.ScaleA);
                    ScaleB = new Vector2State(randomPerComponentValue.ScaleB);
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
    }
}