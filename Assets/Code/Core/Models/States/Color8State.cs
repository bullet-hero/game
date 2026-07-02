using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.Core.Extensions;
using BH.Core.Models.Interfaces;
using BH.SDK.Models.Enum.Values;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Values;
using BH.Shared;
using Unity.Mathematics;
using UnityEngine.Serialization;

namespace BH.Core.Models.States
{
    [Serializable]
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct Color8State : IColor8State, IEquatable<Color8State>
    {
        // size = 80 bytes, elements size = 74 bytes, padding = 6 bytes
        public const int ByteSize = 80;
        
        [FormerlySerializedAs("ValueA1")]
        public float4 valueA1; // 16 bytes
        [FormerlySerializedAs("ValueA2")]
        public float4 valueA2; // 16 bytes
        [FormerlySerializedAs("ValueB1")]
        public float4 valueB1; // 16 bytes
        [FormerlySerializedAs("ValueB2")]
        public float4 valueB2; // 16 bytes
        [FormerlySerializedAs("AdditionalA")]
        public int additionalA; // 4 bytes
        [FormerlySerializedAs("AdditionalB")]
        public int additionalB; // 4 bytes
        [FormerlySerializedAs("TypeA")]
        public ColorType typeA; // 1 byte
        [FormerlySerializedAs("TypeB")]
        public ColorType typeB; // 1 byte

        public static readonly Color8State Default = GetValue(color.white);
        
        public Color8State(IColor valueA, IColor valueB)
        {
            typeA = valueA.GetModelType();
            typeB = valueB.GetModelType();
            
            switch (typeA)
            {
                case ColorType.Value:
                    var colorValue = (ColorValue)valueA;
                    valueA1 = colorValue.ToFloat4();
                    valueA2 = new float4();
                    additionalA = 0;
                    break;
                case ColorType.ThemeRef:
                    var themeRef = (ColorThemeRef)valueA;
                    valueA1 = new float4();
                    valueA2 = new float4();
                    additionalA = themeRef.ThemeColorIndex;
                    break;
                case ColorType.RandomMinMax:
                    var randomMinMax = (ColorMinMax)valueA;
                    valueA1 = randomMinMax.MinToFloat4();
                    valueA2 = randomMinMax.MaxToFloat4();
                    additionalA = 0;
                    break;
                default: throw new ArgumentOutOfRangeException();
            }
            
            switch (typeB)
            {
                case ColorType.Value:
                    var colorValue = (ColorValue)valueA;
                    valueB1 = colorValue.ToFloat4();
                    valueB2 = new float4();
                    additionalB = 0;
                    break;
                case ColorType.ThemeRef:
                    var themeRef = (ColorThemeRef)valueA;
                    valueB1 = new float4();
                    valueB2 = new float4();
                    additionalB = themeRef.ThemeColorIndex;
                    break;
                case ColorType.RandomMinMax:
                    var randomMinMax = (ColorMinMax)valueA;
                    valueB1 = randomMinMax.MinToFloat4();
                    valueB2 = randomMinMax.MaxToFloat4();
                    additionalB = 0;
                    break;
                default: throw new ArgumentOutOfRangeException();
            }
        }
        public Color8State(float4 valueA1, float4 valueA2, float4 valueB1, float4 valueB2,
            int additionalA, int additionalB, ColorType typeA, ColorType typeB)
        {
            this.valueA1 = valueA1;
            this.valueA2 = valueA2;
            this.valueB1 = valueB1;
            this.valueB2 = valueB2;
            this.additionalA = additionalA;
            this.additionalB = additionalB;
            this.typeA = typeA;
            this.typeB = typeB;
        }

        public static Color8State GetValue(float4 value) => new()
        {
            typeA = ColorType.Value,
            typeB = ColorType.Value,
            valueA1 = value,
            valueA2 = new float4(),
            valueB1 = value,
            valueB2 = new float4(),
            additionalA = 0,
            additionalB = 0,
        };
        public static Color8State GetValue(float4 valueA, float4 valueB) => new()
        {
            typeA = ColorType.Value,
            typeB = ColorType.Value,
            valueA1 = valueA,
            valueA2 = new float4(),
            valueB1 = valueB,
            valueB2 = new float4(),
            additionalA = 0,
            additionalB = 0,
        };
        
        public static Color8State GetThemeRef(int colorThemeRef) => new()
        {
            typeA = ColorType.ThemeRef,
            typeB = ColorType.ThemeRef,
            valueA1 = new float4(),
            valueA2 = new float4(),
            valueB1 = new float4(),
            valueB2 = new float4(),
            additionalA = colorThemeRef,
            additionalB = colorThemeRef,
        };
        public static Color8State GetThemeRef(int colorAThemeRef, int colorBThemeRef) => new()
        {
            typeA = ColorType.ThemeRef,
            typeB = ColorType.ThemeRef,
            valueA1 = new float4(),
            valueA2 = new float4(),
            valueB1 = new float4(),
            valueB2 = new float4(),
            additionalA = colorAThemeRef,
            additionalB = colorBThemeRef,
        };
        
        public static Color8State GetRandomMinMax(float4 min, float4 max) => new()
        {
            typeA = ColorType.RandomMinMax,
            typeB = ColorType.RandomMinMax,
            valueA1 = min,
            valueA2 = max,
            valueB1 = min,
            valueB2 = max,
            additionalA = 0,
            additionalB = 0,
        };
        public static Color8State GetRandomMinMax(float4 minA, float4 maxA, float4 minB, float4 maxB) => new()
        {
            typeA = ColorType.RandomMinMax,
            typeB = ColorType.RandomMinMax,
            valueA1 = minA,
            valueA2 = maxA,
            valueB1 = minB,
            valueB2 = maxB,
            additionalA = 0,
            additionalB = 0,
        };

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        ColorType IColor8State.GetTypeA() => typeA;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float4 IColor8State.GetValueA1() => valueA1;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float4 IColor8State.GetValueA2() => valueA2;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int IColor8State.GetAdditionalA() => additionalA;
        

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        ColorType IColor8State.GetTypeB() => typeB;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float4 IColor8State.GetValueB1() => valueB1;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float4 IColor8State.GetValueB2() => valueB2;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int IColor8State.GetAdditionalB() => additionalB;

        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(Color8State other) => StateValuesEquatable.EqualsColor8(ref this, ref other);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override bool Equals(object obj) => obj is Color8State other && Equals(other);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode() => StateValuesEquatable.GetHashCodeColor8(ref this);
    }
}