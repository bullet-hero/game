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
    public struct GradientAlphaKeyState : IFloatState, IEquatable<GradientAlphaKeyState>
    {
        // size = 32 bytes, elements size = 30 bytes, padding = 2 bytes
        public const int ByteSize = 32;
        
        public FloatState Alpha; // 16 bytes
        public float TimeValue; // 4 bytes
        public float TimeValue2; // 4 bytes
        public float TimeAdditional; // 4 bytes
        public FloatType TimeType; // 1 byte
        public bool Active; // 1 byte
        
        public GradientAlphaKeyState(GradientAlphaKeyValue value)
        {
            Alpha = new FloatState(value.Alpha);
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
        public bool Equals(GradientAlphaKeyState other)
        {
            if (!Active) return Active == other.Active;
            return Active == other.Active
                   && Alpha.Equals(other.Alpha)
                   && StateValuesEquatable.EqualsFloat(ref this, ref other);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override bool Equals(object obj) => obj is GradientAlphaKeyState other && Equals(other);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode()
            => HashCode.Combine(Active, Alpha, StateValuesEquatable.GetHashCodeFloat(ref this));
    }
}