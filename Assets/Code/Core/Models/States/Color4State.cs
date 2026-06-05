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
    [Serializable]
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct Color4State : IColor4State, IEquatable<Color4State>
    {
        // size = 48 bytes, elements size = 37 bytes, padding = 11 bytes
        public const int ByteSize = 48;
        
        public float4 value; // 16 bytes
        public float4 value2; // 16 bytes
        public int additional; // 4 bytes
        public readonly ColorType type; // 1 byte

        public static readonly Color4State Default = new() { value = color.white };
        
        public Color4State(IColor value)
        {
            type = value.GetModelType();
            
            switch (type)
            {
                case ColorType.Value:
                    var colorValue = (ColorValue)value;
                    this.value = colorValue.ToFloat4();
                    value2 = new float4();
                    additional = 0;
                    break;
                case ColorType.ThemeRef:
                    var themeRef = (ColorThemeRef)value;
                    this.value = new float4();
                    value2 = new float4();
                    additional = themeRef.ThemeColorIndex;
                    break;
                case ColorType.RandomMinMax:
                    var randomMinMax = (ColorMinMax)value;
                    this.value = randomMinMax.MinToFloat4();
                    value2 = randomMinMax.MaxToFloat4();
                    additional = 0;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
        
        public Color4State(float4 value)
        {
            type = ColorType.Value;
            this.value = value;
            value2 = new float4();
            additional = 0;
        }
        public Color4State(int themeRef)
        {
            type = ColorType.ThemeRef;
            value = new float4();
            value2 = new float4();
            additional = themeRef;
        }
        public Color4State(float4 min, float4 max)
        {
            type = ColorType.RandomMinMax;
            value = min;
            value2 = max;
            additional = 0;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        ColorType IColor4State.GetType() => type;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float4 IColor4State.GetValue() => value;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float4 IColor4State.GetValue2() => value2;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int IColor4State.GetAdditional() => additional;

        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(Color4State other) => StateValuesEquatable.EqualsColor4(ref this, ref other);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override bool Equals(object obj) => obj is Color4State other && Equals(other);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode() => StateValuesEquatable.GetHashCodeColor4(ref this);
    }
}