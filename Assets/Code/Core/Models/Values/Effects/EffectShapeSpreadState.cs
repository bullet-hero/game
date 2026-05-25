using System;
using BH.SDK.Models.Effects;
using BH.SDK.Models.Enum.Effects;
using BH.SDK.Models.Interfaces.Effects;

namespace BH.Core.Models.Values.Effects
{
    public struct EffectShapeSpreadState
    {
        public FloatState Spread;
        public FloatState Speed;
        public EffectShapeSpreadType Type;
        
        public static readonly EffectShapeSpreadState Invalid = new();
        
        public EffectShapeSpreadState(IEffectShapeSpread value)
        {
            Type = value.GetModelType();

            switch (Type)
            {
                case EffectShapeSpreadType.Random:
                    var randomValue = (EffectShapeSpreadRandom)value;
                    Spread = new FloatState(randomValue.Spread);
                    Speed = FloatState.Default;
                    break;
                case EffectShapeSpreadType.Loop:
                    var loopValue = (EffectShapeSpreadLoop)value;
                    Spread = new FloatState(loopValue.Spread);
                    Speed = new FloatState(loopValue.Speed);
                    break;
                case EffectShapeSpreadType.PingPong:
                    var pingPongValue = (EffectShapeSpreadPingPong)value;
                    Spread = new FloatState(pingPongValue.Spread);
                    Speed = new FloatState(pingPongValue.Speed);
                    break;
                case EffectShapeSpreadType.Sine:
                    // var sineValue = (EffectShapeSpreadSine)value;
                    Spread = FloatState.Default;
                    Speed = FloatState.Default;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
    }
}