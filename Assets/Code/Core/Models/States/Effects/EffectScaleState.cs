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
    public struct EffectScaleState
    {
        [AllowNesting, EnableIf(nameof(ShowCurveX))]
        [FormerlySerializedAs("CurveX")]
        public CurveState curveX;
        
        [AllowNesting, EnableIf(nameof(ShowCurveY))]
        [FormerlySerializedAs("CurveY")]
        public CurveState curveY;
        
        [AllowNesting, EnableIf(nameof(ShowScaleA))]
        [FormerlySerializedAs("ScaleA")]
        public Vector2State scaleA;
        
        [AllowNesting, EnableIf(nameof(ShowScaleB))]
        [FormerlySerializedAs("ScaleB")]
        public Vector2State scaleB;
        
        [FormerlySerializedAs("Type")]
        public EffectScaleType type;

        private bool IsValue => type == EffectScaleType.Value;
        private bool IsCurvesOverLife => type == EffectScaleType.CurvesOverLife;
        private bool IsCurvesBySpeed => type == EffectScaleType.CurvesBySpeed;
        private bool IsRandomUniform => type == EffectScaleType.RandomUniform;
        private bool IsRandomPerComponent => type == EffectScaleType.RandomPerComponent;
        
        private bool ShowCurveX => IsCurvesOverLife || IsCurvesBySpeed;
        private bool ShowCurveY => IsCurvesOverLife || IsCurvesBySpeed;
        private bool ShowScaleA => IsValue || IsCurvesBySpeed || IsRandomUniform || IsRandomPerComponent;
        private bool ShowScaleB => IsRandomUniform || IsRandomPerComponent;

        public static readonly EffectScaleState Default = new()
        {
            curveX = CurveState.Default,
            curveY = CurveState.Default,
            scaleA = new Vector2State(new float2(
                EffectRules.Scale.A_X_Default,
                EffectRules.Scale.A_Y_Default)),
            scaleB = new Vector2State(new float2(
                EffectRules.Scale.B_X_Default,
                EffectRules.Scale.B_Y_Default)),
            type = EffectRules.Scale.Type_Default,
        };
        
        public EffectScaleState(IEffectScale value)
        {
            type = value.GetModelType();

            switch (type)
            {
                case EffectScaleType.Value:
                    var valueValue = (EffectScaleValue)value;
                    curveX = CurveState.Default;
                    curveY = CurveState.Default;
                    scaleA = new Vector2State(valueValue.Scale);
                    scaleB = Vector2State.Default;
                    break;
                case EffectScaleType.CurvesOverLife:
                    var lifeValue = (EffectScaleCurvesOverLife)value;
                    curveX = new CurveState(lifeValue.CurveX);
                    curveY = new CurveState(lifeValue.CurveY);
                    scaleA = Vector2State.Default;
                    scaleB = Vector2State.Default;
                    break;
                case EffectScaleType.CurvesBySpeed:
                    var speedValue = (EffectScaleCurvesBySpeed)value;
                    curveX = new CurveState(speedValue.CurveX);
                    curveY = new CurveState(speedValue.CurveY);
                    scaleA = new Vector2State(speedValue.SpeedRange);
                    scaleB = Vector2State.Default;
                    break;
                case EffectScaleType.RandomUniform:
                    var randomUniformValue = (EffectScaleRandomUniform)value;
                    curveX = CurveState.Default;
                    curveY = CurveState.Default;
                    scaleA = new Vector2State(randomUniformValue.ScaleA);
                    scaleB = new Vector2State(randomUniformValue.ScaleB);
                    break;
                case EffectScaleType.RandomPerComponent:
                    var randomPerComponentValue = (EffectScaleRandomPerComponent)value;
                    curveX = CurveState.Default;
                    curveY = CurveState.Default;
                    scaleA = new Vector2State(randomPerComponentValue.ScaleA);
                    scaleB = new Vector2State(randomPerComponentValue.ScaleB);
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
        public EffectScaleState(Vector2State scale)
        {
            curveX = CurveState.Default;
            curveY = CurveState.Default;
            scaleA = scale;
            scaleB = Vector2State.Default;
            type = EffectScaleType.Value;
        }
    }
}