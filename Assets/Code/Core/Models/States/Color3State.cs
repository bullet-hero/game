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
    // alpha is not stored: this state is implicitly fully opaque (alpha = 1)
    [Serializable]
    public struct Color3State : IColor3State, IEquatable<Color3State>
    {
        [FormerlySerializedAs("Value1")]
        public float3 value1;
        [FormerlySerializedAs("Value2")]
        public float3 value2;
        [FormerlySerializedAs("Additional")]
        public int additional;
        [FormerlySerializedAs("Type")]
        public ColorType type;

        public static readonly Color3State Default = GetValue(color.white.xyz);

        public Color3State(IColor3 value)
        {
            type = value.GetModelType();

            switch (type)
            {
                case ColorType.Value:
                    var colorValue = (Color3Value)value;
                    value1 = colorValue.ToFloat3();
                    value2 = new float3();
                    additional = 0;
                    break;
                case ColorType.ThemeRef:
                    var themeRef = (Color3ThemeRef)value;
                    value1 = new float3();
                    value2 = new float3();
                    additional = themeRef.ThemeColorIndex;
                    break;
                case ColorType.RandomMinMax:
                    var randomMinMax = (Color3MinMax)value;
                    value1 = randomMinMax.MinToFloat3();
                    value2 = randomMinMax.MaxToFloat3();
                    additional = 0;
                    break;
                case ColorType.RandomMinMaxUniform:
                    var randomMinMaxUniform = (Color3MinMaxUniform)value;
                    value1 = randomMinMaxUniform.MinToFloat3();
                    value2 = randomMinMaxUniform.MaxToFloat3();
                    additional = 0;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
        public Color3State(float3 value1, float3 value2, int additional, ColorType type)
        {
            this.value1 = value1;
            this.value2 = value2;
            this.additional = additional;
            this.type = type;
        }

        public static Color3State GetValue(float3 value) => new()
        {
            type = ColorType.Value,
            value1 = value,
            value2 = new float3(),
            additional = 0,
        };

        public static Color3State GetThemeRef(int colorThemeRef) => new()
        {
            type = ColorType.ThemeRef,
            value1 = new float3(),
            value2 = new float3(),
            additional = colorThemeRef,
        };

        public static Color3State GetRandomMinMax(float3 min, float3 max) => new()
        {
            type = ColorType.RandomMinMax,
            value1 = min,
            value2 = max,
            additional = 0,
        };

        public Color3State(float3 color)
        {
            type = ColorType.Value;
            value1 = color;
            value2 = new float3();
            additional = 0;
        }
        public Color3State(int themeRef)
        {
            type = ColorType.ThemeRef;
            value1 = new float3();
            value2 = new float3();
            additional = themeRef;
        }
        public Color3State(float3 min, float3 max)
        {
            type = ColorType.RandomMinMax;
            value1 = min;
            value2 = max;
            additional = 0;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ColorType GetStateType() => type;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float3 GetValue() => value1;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float3 GetValue2() => value2;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetAdditional() => additional;


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(Color3State other) => StateValuesEquatable.EqualsColor3(ref this, ref other);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override bool Equals(object obj) => obj is Color3State other && Equals(other);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode() => StateValuesEquatable.GetHashCodeColor3(ref this);
    }
}
