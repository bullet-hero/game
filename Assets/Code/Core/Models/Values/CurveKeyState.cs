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
    public struct CurveKeyState : IFloatState, IEquatable<CurveKeyState>
    {
        // size = 48 bytes, elements size = 48 bytes, padding = 0 bytes
        public const int ByteSize = 48;

        // TODO add is active
        public FloatState Value; // 16 bytes
        public float InTangent; // 4 bytes
        public float OutTangent; // 4 bytes
        public float InWeight; // 4 bytes
        public float OutWeight; // 4 bytes
        
        public float TimeValue; // 4 bytes
        public float TimeValue2; // 4 bytes
        public float TimeAdditional; // 4 bytes
        public FloatType TimeType; // 1 byte
        public bool Active; // 1 byte

        public CurveKeyState(CurveKeyframeValue value)
        {
            Value = new FloatState(value.Value);
            InTangent = value.InTangent.Value;
            OutTangent = value.OutTangent.Value;
            InWeight = value.InWeight.Value;
            OutWeight = value.OutWeight.Value;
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
        public bool Equals(CurveKeyState other)
        {
            if (!Active) return Active == other.Active;
            return Active == other.Active
                   && Value.Equals(other.Value) 
                   && InTangent.Equals(other.InTangent) 
                   && OutTangent.Equals(other.OutTangent) 
                   && InWeight.Equals(other.InWeight) 
                   && OutWeight.Equals(other.OutWeight) 
                   && StateValuesEquatable.EqualsFloat(ref this, ref other);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override bool Equals(object obj) => obj is CurveKeyState other && Equals(other);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode() => HashCode.Combine(Active, Value, 
            InTangent, OutTangent, InWeight, OutWeight, StateValuesEquatable.GetHashCodeFloat(ref this));
    }
}