using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BHSDK.Models.Enum.Values;
using BHSDK.Models.Values;
using Core.Extensions;
using Core.Models.Interfaces;

namespace Core.Models.Values
{
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct GradientColorKeyState : IFloatState, IEquatable<GradientColorKeyState>
    {
        // size = 64 bytes, elements size = 62 bytes, padding = 2 bytes
        public const int ByteSize = 64;
        
        public Color4State ColorHDR; // 48 bytes
        public float TimeValue; // 4 bytes
        public float TimeValue2; // 4 bytes
        public float TimeAdditional; // 4 bytes
        public FloatType TimeType; // 1 byte
        public bool Active; // 1 byte
        
        public GradientColorKeyState(GradientColorKeyValue value)
        {
            ColorHDR = new Color4State(value.ColorHDR);
            TimeType = value.Time.GetModelType();
            Active = true;

            switch (TimeType)
            {
                case FloatType.Value:
                    var floatValue = (FloatValue)value.Time;
                    TimeValue = floatValue.Value;
                    TimeValue2 = 0f;
                    TimeAdditional = 0f;
                    break;
                case FloatType.RandomMinMax:
                    var floatRandomMinMax = (FloatMinMax)value.Time;
                    TimeValue = floatRandomMinMax.Min;
                    TimeValue2 = floatRandomMinMax.Max;
                    TimeAdditional = 0f;
                    break;
                case FloatType.RandomMinMaxStep:
                    var floatRandomMinMaxStep = (FloatMinMaxStep)value.Time;
                    TimeValue = floatRandomMinMaxStep.Min;
                    TimeValue2 = floatRandomMinMaxStep.Max;
                    TimeAdditional = floatRandomMinMaxStep.Step;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        FloatType IFloatState.GetType() => TimeType;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IFloatState.GetValue() => TimeValue;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IFloatState.GetValue2() => TimeValue2;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IFloatState.GetAdditional() => TimeAdditional;

        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(GradientColorKeyState other)
        {
            if (!Active) return Active == other.Active;
            return Active == other.Active && ColorHDR.Equals(other.ColorHDR) &&
                   StateValuesEquatable.EqualsFloat(ref this, ref other);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override bool Equals(object obj) => obj is GradientColorKeyState other && Equals(other);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode()
            => HashCode.Combine(Active, ColorHDR, StateValuesEquatable.GetHashCodeFloat(ref this));
    }
}