using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.Core.Extensions;
using BH.Core.Models.Interfaces;
using BH.SDK.Models.Enum.Values;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Values;

namespace BH.Core.Models.Values
{
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct FloatState : IFloatState, IEquatable<FloatState>
    {
        // size = 16 bytes, elements size = 13 bytes, padding = 3 bytes
        public const int ByteSize = 16;
        
        public float Value; // 4 bytes
        public float Value2; // 4 bytes
        public float Additional; // 4 bytes
        public FloatType Type; // 1 byte
        
        public static readonly FloatState Default = new();
        
        public FloatState(IFloat value)
        {
            Type = value.GetModelType();

            switch (Type)
            {
                case FloatType.Value:
                    var floatValue = (FloatValue)value;
                    Value = floatValue.Value;
                    Value2 = 0f;
                    Additional = 0f;
                    break;
                case FloatType.RandomMinMax:
                    var floatRandomMinMax = (FloatMinMax)value;
                    Value = floatRandomMinMax.Min;
                    Value2 = floatRandomMinMax.Max;
                    Additional = 0f;
                    break;
                case FloatType.RandomMinMaxStep:
                    var floatRandomMinMaxStep = (FloatMinMaxStep)value;
                    Value = floatRandomMinMaxStep.Min;
                    Value2 = floatRandomMinMaxStep.Max;
                    Additional = floatRandomMinMaxStep.Step;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
        public FloatState(float value)
        {
            Type = FloatType.Value;
            Value = value;
            Value2 = 0f;
            Additional = 0f;
        }
        public FloatState(float min, float max)
        {
            Type = FloatType.RandomMinMax;
            Value = min;
            Value2 = max;
            Additional = 0f;
        }
        public FloatState(float min, float max, float step)
        {
            Type = FloatType.RandomMinMaxStep;
            Value = min;
            Value2 = max;
            Additional = step;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        FloatType IFloatState.GetType() => Type;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IFloatState.GetValue() => Value;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IFloatState.GetValue2() => Value2;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IFloatState.GetAdditional() => Additional;

        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(FloatState other) => StateValuesEquatable.EqualsFloat(ref this, ref other);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override bool Equals(object obj) => obj is FloatState other && Equals(other);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode() => StateValuesEquatable.GetHashCodeFloat(ref this);
    }
}