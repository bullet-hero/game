using System;
using BH.SDK.Models.Effects;
using BH.SDK.Models.Enum.Effects;
using BH.SDK.Models.Interfaces.Effects;
using BH.SDK.Rules;
using Unity.Mathematics;
using UnityEngine.Serialization;

namespace BH.Core.Models.States
{
    [Serializable]
    public struct EffectColorState
    {
        [FormerlySerializedAs("Gradient")]
        public GradientState gradient;
        [FormerlySerializedAs("ColorA")]
        public Color4State colorA;
        [FormerlySerializedAs("ColorB")]
        public Color4State colorB;
        [FormerlySerializedAs("SpeedRange")]
        public Vector2State speedRange;
        [FormerlySerializedAs("Type")]
        public EffectColorType type;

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
                    colorA = new Color4State(valueValue.Color);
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
                    colorA = new Color4State(randomUniformValue.ColorA);
                    colorB = new Color4State(randomUniformValue.ColorB);
                    speedRange = Vector2State.Default;
                    break;
                case EffectColorType.RandomPerComponent:
                    var randomPerComponentValue = (EffectColorRandomPerComponent)value;
                    gradient = GradientState.Default;
                    colorA = new Color4State(randomPerComponentValue.ColorA);
                    colorB = new Color4State(randomPerComponentValue.ColorB);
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