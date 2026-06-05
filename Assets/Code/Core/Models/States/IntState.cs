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
    public struct IntState : IIntState, IEquatable<IntState>
    {
        // size = 16 bytes, elements size = 13 bytes, padding = 3 bytes
        public const int ByteSize = 16;
        
        public int value; // 4 bytes
        public int value2; // 4 bytes
        public int additional; // 4 bytes
        public IntType type; // 1 byte
        
        public static readonly IntState Default = new();
        
        public IntState(IInt value)
        {
            type = value.GetModelType();

            switch (type)
            {
                case IntType.Value:
                    var intValue = (IntValue)value;
                    this.value = intValue.Value;
                    value2 = 0;
                    additional = 0;
                    break;
                case IntType.RandomMinMax:
                    var intRandomMinMax = (IntMinMax)value;
                    this.value = intRandomMinMax.Min;
                    value2 = intRandomMinMax.Max;
                    additional = 0;
                    break;
                case IntType.RandomMinMaxStep:
                    var intRandomMinMaxStep = (IntMinMaxStep)value;
                    this.value = intRandomMinMaxStep.Min;
                    value2 = intRandomMinMaxStep.Max;
                    additional = intRandomMinMaxStep.Step;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
        public IntState(int value)
        {
            type = IntType.Value;
            this.value = value;
            value2 = 0;
            additional = 0;
        }
        public IntState(int min, int max)
        {
            type = IntType.RandomMinMax;
            value = min;
            value2 = max;
            additional = 0;
        }
        public IntState(int min, int max, int step)
        {
            type = IntType.RandomMinMaxStep;
            value = min;
            value2 = max;
            additional = step;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        IntType IIntState.GetType() => type;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int IIntState.GetValue() => value;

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