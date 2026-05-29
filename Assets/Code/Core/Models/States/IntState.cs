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
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct IntState : IIntState, IEquatable<IntState>
    {
        // size = 16 bytes, elements size = 13 bytes, padding = 3 bytes
        public const int ByteSize = 16;
        
        public int Value; // 4 bytes
        public int Value2; // 4 bytes
        public int Additional; // 4 bytes
        public IntType Type; // 1 byte
        
        public static readonly IntState Default = new();
        
        public IntState(IInt value)
        {
            Type = value.GetModelType();

            switch (Type)
            {
                case IntType.Value:
                    var intValue = (IntValue)value;
                    Value = intValue.Value;
                    Value2 = 0;
                    Additional = 0;
                    break;
                case IntType.RandomMinMax:
                    var intRandomMinMax = (IntMinMax)value;
                    Value = intRandomMinMax.Min;
                    Value2 = intRandomMinMax.Max;
                    Additional = 0;
                    break;
                case IntType.RandomMinMaxStep:
                    var intRandomMinMaxStep = (IntMinMaxStep)value;
                    Value = intRandomMinMaxStep.Min;
                    Value2 = intRandomMinMaxStep.Max;
                    Additional = intRandomMinMaxStep.Step;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
        public IntState(int value)
        {
            Type = IntType.Value;
            Value = value;
            Value2 = 0;
            Additional = 0;
        }
        public IntState(int min, int max)
        {
            Type = IntType.RandomMinMax;
            Value = min;
            Value2 = max;
            Additional = 0;
        }
        public IntState(int min, int max, int step)
        {
            Type = IntType.RandomMinMaxStep;
            Value = min;
            Value2 = max;
            Additional = step;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        IntType IIntState.GetType() => Type;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int IIntState.GetValue() => Value;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int IIntState.GetValue2() => Value2;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int IIntState.GetAdditional() => Additional;

        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(IntState other) => StateValuesEquatable.EqualsInt(ref this, ref other);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override bool Equals(object obj) => obj is IntState other && Equals(other);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode() => StateValuesEquatable.GetHashCodeInt(ref this);
    }
}