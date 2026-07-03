using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.Core.Extensions;
using BH.Core.Models.Interfaces;
using BH.SDK.Models.Enum.Values;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Values;
using UnityEngine.Serialization;

namespace BH.Core.Models.States
{
    [Serializable]
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct IntState : IIntState, IEquatable<IntState>
    {
        // size = 16 bytes, elements size = 13 bytes, padding = 3 bytes
        public const int ByteSize = 16;
        
        [FormerlySerializedAs("Value1")]
        public int value1; // 4 bytes
        [FormerlySerializedAs("Value2")]
        public int value2; // 4 bytes
        [FormerlySerializedAs("Additional")]
        public int additional; // 4 bytes
        [FormerlySerializedAs("Type")]
        public IntType type; // 1 byte
        
        public static readonly IntState Default = new();
        
        public IntState(IInt value)
        {
            type = value.GetModelType();

            switch (type)
            {
                case IntType.Value:
                    var intValue = (IntValue)value;
                    this.value1 = intValue.Value;
                    value2 = 0;
                    additional = 0;
                    break;
                case IntType.RandomMinMax:
                    var intRandomMinMax = (IntMinMax)value;
                    this.value1 = intRandomMinMax.Min;
                    value2 = intRandomMinMax.Max;
                    additional = 0;
                    break;
                case IntType.RandomMinMaxStep:
                    var intRandomMinMaxStep = (IntMinMaxStep)value;
                    this.value1 = intRandomMinMaxStep.Min;
                    value2 = intRandomMinMaxStep.Max;
                    additional = intRandomMinMaxStep.Step;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
        public IntState(int value1)
        {
            type = IntType.Value;
            this.value1 = value1;
            value2 = 0;
            additional = 0;
        }
        public IntState(int min, int max)
        {
            type = IntType.RandomMinMax;
            value1 = min;
            value2 = max;
            additional = 0;
        }
        public IntState(int min, int max, int step)
        {
            type = IntType.RandomMinMaxStep;
            value1 = min;
            value2 = max;
            additional = step;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        IntType IIntState.GetType() => type;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int IIntState.GetValue() => value1;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int IIntState.GetValue2() => value2;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int IIntState.GetAdditional() => additional;

        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(IntState other) => StateValuesEquatable.EqualsInt(ref this, ref other);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override bool Equals(object obj) => obj is IntState other && Equals(other);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode() => StateValuesEquatable.GetHashCodeInt(ref this);
    }
}