using System;
using BH.SDK.Models.Effects;
using BH.SDK.Models.Enums.Effects;
using BH.SDK.Models.Interfaces.Effects;
using BH.SDK.Rules;
using NaughtyAttributes;
using Unity.Mathematics;
using UnityEngine.Serialization;

namespace BH.Core.Models.States
{
    [Serializable]
    public struct EffectColorState
    {
        [AllowNesting, EnableIf(nameof(ShowColorA))]
        [FormerlySerializedAs("ColorA")]
        public Color4State colorA;
        
        [AllowNesting, EnableIf(nameof(ShowColorB))]
        [FormerlySerializedAs("ColorB")]
        public Color4State colorB;
        
        [AllowNesting, EnableIf(nameof(ShowSpeedRange))]
        [FormerlySerializedAs("SpeedRange")]
        public Vector2State speedRange;
        
        [FormerlySerializedAs("Type")]
        public EffectColorType type;

        private bool IsValue => type == EffectColorType.Value;
        private bool IsGradientOverLife => type == EffectColorType.GradientOverLife;
        private bool IsGradientBySpeed => type == EffectColorType.GradientBySpeed;
        private bool IsRandomUniform => type == EffectColorType.RandomUniform;
        private bool IsRandomPerComponent => type == EffectColorType.RandomPerComponent;
        private bool IsGradientRandom => type == EffectColorType.GradientRandom;
        
        private bool ShowColorA => IsValue || IsRandomUniform || IsRandomPerComponent;
        private bool ShowColorB => IsRandomUniform || IsRandomPerComponent;
        private bool ShowSpeedRange => IsGradientBySpeed;
        
        public static readonly EffectColorState Default = new()
        {
            colorA = new Color4State(new float4(
                EffectRules.Color.A_R_Default,
                EffectRules.Color.A_G_Default,
                EffectRules.Color.A_B_Default,
                EffectRules.Color.A_A_Default)),
            colorB = new Color4State(new float4(
                EffectRules.Color.B_R_Default,
                EffectRules.Color.B_G_Default,
                EffectRules.Color.B_B_Default,
                EffectRules.Color.B_A_Default)),
            speedRange = new Vector2State(new float2(
                EffectRules.Color.BySpeedRange_X_Default,
                EffectRules.Color.BySpeedRange_Y_Default)),
            type = EffectRules.Color.Type_Default,
        };
        
        public EffectColorState(IEffectColor value)
        {
            type = value.GetModelType();

            switch (type)
            {
                case EffectColorType.Value:
                    var valueValue = (EffectColorValue)value;
                    colorA = new Color4State(valueValue.Color4);
                    colorB = Color4State.Default;
                    speedRange = Vector2State.Default;
                    break;
                case EffectColorType.GradientOverLife:
                    colorA = Color4State.Default;
                    colorB = Color4State.Default;
                    speedRange = Vector2State.Default;
                    break;
                case EffectColorType.GradientBySpeed:
                    var speedValue = (EffectColorGradientBySpeed)value;
                    colorA = Color4State.Default;
                    colorB = Color4State.Default;
                    speedRange = new Vector2State(speedValue.SpeedRange);
                    break;
                case EffectColorType.RandomUniform:
                    var randomUniformValue = (EffectColorRandomUniform)value;
                    colorA = new Color4State(randomUniformValue.Color4A);
                    colorB = new Color4State(randomUniformValue.Color4B);
                    speedRange = Vector2State.Default;
                    break;
                case EffectColorType.RandomPerComponent:
                    var randomPerComponentValue = (EffectColorRandomPerComponent)value;
                    colorA = new Color4State(randomPerComponentValue.Color4A);
                    colorB = new Color4State(randomPerComponentValue.Color4B);
                    speedRange = Vector2State.Default;
                    break;
                case EffectColorType.GradientRandom:
                    colorA = Color4State.Default;
                    colorB = Color4State.Default;
                    speedRange = Vector2State.Default;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
        public EffectColorState(Color4State color)
        {
            colorA = color;
            colorB = Color4State.Default;
            speedRange = Vector2State.Default;
            type = EffectColorType.Value;
        }

        // The two gradient-taking constructors are gone with the field: a gradient is content and
        // lives in EffectCurveRegistry, so "make a gradient colour state" is now two writes at two
        // different addresses and cannot be one constructor call. Set the type here, write the
        // gradient there.

        /// <summary> A gradient-typed colour state. The gradient itself goes into
        /// EffectCurveRegistry under the same EffectId. </summary>
        public EffectColorState(EffectColorType gradientType, Vector2State speedRange)
        {
            colorA = Color4State.Default;
            colorB = Color4State.Default;
            this.speedRange = speedRange;
            type = gradientType;
        }
    }
}