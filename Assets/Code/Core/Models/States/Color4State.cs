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

namespace BH.Core.Models.States
{
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct Color4State : IColor4State, IEquatable<Color4State>
    {
        // size = 48 bytes, elements size = 37 bytes, padding = 11 bytes
        public const int ByteSize = 48;
        
        public float4 Value; // 16 bytes
        public float4 Value2; // 16 bytes
        public int Additional; // 4 bytes
        public readonly ColorType Type; // 1 byte

        public static readonly Color4State Default = new() { Value = color.white };
        
        public Color4State(IColor value)
        {
            Type = value.GetModelType();
            
            switch (Type)
            {
                case ColorType.Value:
                    var colorValue = (ColorValue)value;
                    Value = colorValue.ToFloat4();
                    Value2 = new float4();
                    Additional = 0;
                    break;
                case ColorType.ThemeRef:
                    var themeRef = (ColorThemeRef)value;
                    Value = new float4();
                    Value2 = new float4();
                    Additional = themeRef.ThemeColorIndex;
                    break;
                case ColorType.RandomMinMax:
                    var randomMinMax = (ColorMinMax)value;
                    Value = randomMinMax.MinToFloat4();
                    Value2 = randomMinMax.MaxToFloat4();
                    Additional = 0;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
        
        public Color4State(float4 value)
        {
            Type = ColorType.Value;
            Value = value;
            Value2 = new float4();
            Additional = 0;
        }
        public Color4State(int themeRef)
        {
            Type = ColorType.ThemeRef;
            Value = new float4();
            Value2 = new float4();
            Additional = themeRef;
        }
        public Color4State(float4 min, float4 max)
        {
            Type = ColorType.RandomMinMax;
            Value = min;
            Value2 = max;
            Additional = 0;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        ColorType IColor4State.GetType() => Type;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float4 IColor4State.GetValue() => Value;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float4 IColor4State.GetValue2() => Value2;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int IColor4State.GetAdditional() => Additional;

        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(Color4State other) => StateValuesEquatable.EqualsColor4(ref this, ref other);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override bool Equals(object obj) => obj is Color4State other && Equals(other);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode() => StateValuesEquatable.GetHashCodeColor4(ref this);
    }
}