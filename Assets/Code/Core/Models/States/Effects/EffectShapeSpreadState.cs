using System;
using BH.SDK.Models.Effects;
using BH.SDK.Models.Enums.Effects;
using BH.SDK.Models.Interfaces.Effects;
using BH.SDK.Rules;
using NaughtyAttributes;
using UnityEngine.Serialization;

namespace BH.Core.Models.States
{
    [Serializable]
    public struct EffectShapeSpreadState
    {
        [AllowNesting, EnableIf(nameof(ShowSpread))]
        [FormerlySerializedAs("Spread")]
        public FloatState spread;
        
        [AllowNesting, EnableIf(nameof(ShowSpeed))]
        [FormerlySerializedAs("Speed")]
        public FloatState speed;
        
        [FormerlySerializedAs("Type")]
        public EffectShapeSpreadType type;

        private bool IsRandom => type == EffectShapeSpreadType.Random;
        private bool IsLoop => type == EffectShapeSpreadType.Loop;
        private bool IsPingPong => type == EffectShapeSpreadType.PingPong;
        private bool IsSine => type == EffectShapeSpreadType.Sine;
        
        private bool ShowSpread => IsRandom || IsLoop || IsPingPong;
        private bool ShowSpeed => IsLoop || IsPingPong;
        
        public static readonly EffectShapeSpreadState Default = new()
        {
            spread = new FloatState(EffectRules.ShapeSpread.Spread_Default),
            speed = new FloatState(EffectRules.ShapeSpread.Speed_Default),
            type = EffectRules.ShapeSpread.Type_Default
        };
        
        public static readonly EffectShapeSpreadState Invalid = new();
        
        public EffectShapeSpreadState(IEffectShapeSpread value)
        {
            type = value.GetModelType();

            switch (type)
            {
                case EffectShapeSpreadType.Random:
                    var randomValue = (EffectShapeSpreadRandom)value;
                    spread = new FloatState(randomValue.Spread);
                    speed = FloatState.Default;
                    break;
                case EffectShapeSpreadType.Loop:
                    var loopValue = (EffectShapeSpreadLoop)value;
                    spread = new FloatState(loopValue.Spread);
                    speed = new FloatState(loopValue.Speed);
                    break;
                case EffectShapeSpreadType.PingPong:
                    var pingPongValue = (EffectShapeSpreadPingPong)value;
                    spread = new FloatState(pingPongValue.Spread);
                    speed = new FloatState(pingPongValue.Speed);
                    break;
                case EffectShapeSpreadType.Sine:
                    // var sineValue = (EffectShapeSpreadSine)value;
                    spread = FloatState.Default;
                    speed = FloatState.Default;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
        public EffectShapeSpreadState(FloatState spread)
        {
            this.spread = spread;
            speed = FloatState.Default;
            type = EffectShapeSpreadType.Random;
        }
    }
}