using System;
using System.Runtime.CompilerServices;
using BH.Core.Extensions;
using BH.Core.Models.Interfaces;
using BH.SDK;
using BH.SDK.Models.Enums.Values;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Values;
using BH.Shared;
using Unity.Mathematics;
using UnityEngine.Serialization;

namespace BH.Core.Models.States
{
    [Serializable]
    public struct Color4State : IColor4State, IEquatable<Color4State>
    {
        [FormerlySerializedAs("Value1")]
        public float4 value1;
        [FormerlySerializedAs("Value2")]
        public float4 value2;
        [FormerlySerializedAs("Additional")]
        public int additional;
        [FormerlySerializedAs("Type")]
        public ColorType type;

        public static readonly Color4State Default = GetValue(color.white);
        
        public Color4State(IColor4 value)
        {
            type = value.GetModelType();
            
            switch (type)
            {
                case ColorType.Value:
                    var colorValue = (Color4Value)value;
                    value1 = colorValue.ToFloat4();
                    value2 = new float4();
                    additional = 0;
                    break;
                case ColorType.ThemeRef:
                    var themeRef = (Color4ThemeRef)value;
                    value1 = new float4();
                    value2 = new float4();
                    additional = themeRef.ThemeColorIndex;
                    break;
                case ColorType.RandomMinMax:
                    var randomMinMax = (Color4MinMax)value;
                    value1 = randomMinMax.MinToFloat4();
                    value2 = randomMinMax.MaxToFloat4();
                    additional = 0;
                    break;
                case ColorType.RandomMinMaxUniform:
                    var randomMinMaxUniform = (Color4MinMaxUniform)value;
                    value1 = randomMinMaxUniform.MinToFloat4();
                    value2 = randomMinMaxUniform.MaxToFloat4();
                    additional = 0;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
        public Color4State(float4 value1, float4 value2, int additional, ColorType type)
        {
            this.value1 = value1;
            this.value2 = value2;
            this.additional = additional;
            this.type = type;
        }

        public static Color4State GetValue(float4 value) => new()
        {
            type = ColorType.Value,
            value1 = value,
            value2 = new float4(),
            additional = 0,
        };
        
        public static Color4State GetThemeRef(int colorThemeRef) => new()
        {
            type = ColorType.ThemeRef,
            value1 = new float4(),
            value2 = new float4(),
            additional = colorThemeRef,
        };
        
        public static Color4State GetRandomMinMax(float4 min, float4 max) => new()
        {
            type = ColorType.RandomMinMax,
            value1 = min,
            value2 = max,
            additional = 0,
        };
        
        public Color4State(float4 color)
        {
            type = ColorType.Value;
            value1 = color;
            value2 = new float4();
            additional = 0;
        }
        public Color4State(int themeRef)
        {
            type = ColorType.ThemeRef;
            value1 = new float4();
            value2 = new float4();
            additional = themeRef;
        }
        public Color4State(float4 min, float4 max)
        {
            type = ColorType.RandomMinMax;
            value1 = min;
            value2 = max;
            additional = 0;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ColorType GetStateType() => type;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float4 GetValue() => value1;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float4 GetValue2() => value2;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetAdditional() => additional;

        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(Color4State other) => StateValuesEquatable.EqualsColor4(ref this, ref other);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override bool Equals(object obj) => obj is Color4State other && Equals(other);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode() => StateValuesEquatable.GetHashCodeColor4(ref this);
    }
}