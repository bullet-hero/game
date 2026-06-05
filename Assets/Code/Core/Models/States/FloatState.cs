using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.Core.Extensions;
using BH.Core.Models.Interfaces;
using BH.SDK.Models.Enum.Values;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Values;

namespace BH.Core.Models.States
{
    [Serializable]
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct FloatState : IFloatState, IEquatable<FloatState>
    {
        // size = 16 bytes, elements size = 13 bytes, padding = 3 bytes
        public const int ByteSize = 16;
        
        public float value; // 4 bytes
        public float value2; // 4 bytes
        public float additional; // 4 bytes
        public FloatType type; // 1 byte
        
        public static readonly FloatState Default = new();
        
        public FloatState(IFloat value)
        {
            type = value.GetModelType();

            switch (type)
            {
                case FloatType.Value:
                    var floatValue = (FloatValue)value;
                    this.value = floatValue.Value;
                    value2 = 0f;
                    additional = 0f;
                    break;
                case FloatType.RandomMinMax:
                    var floatRandomMinMax = (FloatMinMax)value;
                    this.value = floatRandomMinMax.Min;
                    value2 = floatRandomMinMax.Max;
                    additional = 0f;
                    break;
                case FloatType.RandomMinMaxStep:
                    var floatRandomMinMaxStep = (FloatMinMaxStep)value;
                    this.value = floatRandomMinMaxStep.Min;
                    value2 = floatRandomMinMaxStep.Max;
                    additional = floatRandomMinMaxStep.Step;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
        public FloatState(float value)
        {
            type = FloatType.Value;
            this.value = value;
            value2 = 0f;
            additional = 0f;
        }
        public FloatState(float min, float max)
        {
            type = FloatType.RandomMinMax;
            value = min;
            value2 = max;
            additional = 0f;
        }
        public FloatState(float min, float max, float step)
        {
            type = FloatType.RandomMinMaxStep;
            value = min;
            value2 = max;
            additional = step;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        FloatType IFloatState.GetType() => type;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IFloatState.GetValue() => value;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IFloatState.GetValue2() => value2;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IFloatState.GetAdditional() => additional;

        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(FloatState other) => StateValuesEquatable.EqualsFloat(ref this, ref other);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override bool Equals(object obj) => obj is FloatState other && Equals(other);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode() => StateValuesEquatable.GetHashCodeFloat(ref this);
    }
}