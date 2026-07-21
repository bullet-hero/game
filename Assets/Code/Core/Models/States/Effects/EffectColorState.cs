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
    public struct EffectColorState
    {
        [AllowNesting, EnableIf(nameof(ShowGradient))]
        [FormerlySerializedAs("Gradient")]
        public GradientState gradient;
        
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
        
        private bool ShowGradient => IsGradientOverLife || IsGradientBySpeed || IsGradientRandom;
        private bool ShowColorA => IsValue || IsRandomUniform || IsRandomPerComponent;
        private bool ShowColorB => IsRandomUniform || IsRandomPerComponent;
        private bool ShowSpeedRange => IsGradientBySpeed;
        
        public static readonly EffectColorState Default = new()
        {
            gradient = GradientState.Default,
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
                    gradient = GradientState.Default;
                    colorA = new Color4State(valueValue.Color4);
                    colorB = Color4State.Default;
                    speedRange = Vector2State.Default;
                    break;
                case EffectColorType.GradientOverLife:
                    var lifeValue = (EffectColorGradientOverLife)value;
                    gradient = new GradientState(lifeValue.Gradient);
                    colorA = Color4State.Default;
                    colorB = Color4State.Default;
                    speedRange = Vector2State.Default;
                    break;
                case EffectColorType.GradientBySpeed:
                    var speedValue = (EffectColorGradientBySpeed)value;
                    gradient = new GradientState(speedValue.Gradient);
                    colorA = Color4State.Default;
                    colorB = Color4State.Default;
                    speedRange = new Vector2State(speedValue.SpeedRange);
                    break;
                case EffectColorType.RandomUniform:
                    var randomUniformValue = (EffectColorRandomUniform)value;
                    gradient = GradientState.Default;
                    colorA = new Color4State(randomUniformValue.Color4A);
                    colorB = new Color4State(randomUniformValue.Color4B);
                    speedRange = Vector2State.Default;
                    break;
                case EffectColorType.RandomPerComponent:
                    var randomPerComponentValue = (EffectColorRandomPerComponent)value;
                    gradient = GradientState.Default;
                    colorA = new Color4State(randomPerComponentValue.Color4A);
                    colorB = new Color4State(randomPerComponentValue.Color4B);
                    speedRange = Vector2State.Default;
                    break;
                case EffectColorType.GradientRandom:
                    var randomGradientValue = (EffectColorGradientRandom)value;
                    gradient = new GradientState(randomGradientValue.Gradient);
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
            gradient = GradientState.Default;
            colorA = color;
            colorB = Color4State.Default;
            speedRange = Vector2State.Default;
            type = EffectColorType.Value;
        }
        public EffectColorState(GradientState gradient)
        {
            this.gradient = gradient;
            colorA = Color4State.Default;
            colorB = Color4State.Default;
            speedRange = Vector2State.Default;
            type = EffectColorType.GradientOverLife;
        }
        public EffectColorState(GradientState gradient, Vector2State speedRange)
        {
            this.gradient = gradient;
            colorA = Color4State.Default;
            colorB = Color4State.Default;
            this.speedRange = speedRange;
            type = EffectColorType.GradientBySpeed;
        }
    }
}