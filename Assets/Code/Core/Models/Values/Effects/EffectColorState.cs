using System;
using BH.SDK.Models.Effects;
using BH.SDK.Models.Enum.Effects;
using BH.SDK.Models.Interfaces.Effects;

namespace BH.Core.Models.Values.Effects
{
    public struct EffectColorState
    {
        public GradientState Gradient;
        public Color4State ColorA;
        public Color4State ColorB;
        public Vector2State SpeedRange;
        public EffectColorType Type;
        
        public EffectColorState(IEffectColor value)
        {
            Type = value.GetModelType();

            switch (Type)
            {
                case EffectColorType.Value:
                    var valueValue = (EffectColorValue)value;
                    Gradient = GradientState.Default;
                    ColorA = new Color4State(valueValue.Color);
                    ColorB = Color4State.Default;
                    SpeedRange = Vector2State.Default;
                    break;
                case EffectColorType.GradientOverLife:
                    var lifeValue = (EffectColorGradientOverLife)value;
                    Gradient = new GradientState(lifeValue.Gradient);
                    ColorA = Color4State.Default;
                    ColorB = Color4State.Default;
                    SpeedRange = Vector2State.Default;
                    break;
                case EffectColorType.GradientBySpeed:
                    var speedValue = (EffectColorGradientBySpeed)value;
                    Gradient = new GradientState(speedValue.Gradient);
                    ColorA = Color4State.Default;
                    ColorB = Color4State.Default;
                    SpeedRange = new Vector2State(speedValue.SpeedRange);
                    break;
                case EffectColorType.RandomUniform:
                    var randomUniformValue = (EffectColorRandomUniform)value;
                    Gradient = GradientState.Default;
                    ColorA = new Color4State(randomUniformValue.ColorA);
                    ColorB = new Color4State(randomUniformValue.ColorB);
                    SpeedRange = Vector2State.Default;
                    break;
                case EffectColorType.RandomPerComponent:
                    var randomPerComponentValue = (EffectColorRandomPerComponent)value;
                    Gradient = GradientState.Default;
                    ColorA = new Color4State(randomPerComponentValue.ColorA);
                    ColorB = new Color4State(randomPerComponentValue.ColorB);
                    SpeedRange = Vector2State.Default;
                    break;
                case EffectColorType.GradientRandom:
                    var randomGradientValue = (EffectColorGradientRandom)value;
                    Gradient = new GradientState(randomGradientValue.Gradient);
                    ColorA = Color4State.Default;
                    ColorB = Color4State.Default;
                    SpeedRange = Vector2State.Default;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
    }
}