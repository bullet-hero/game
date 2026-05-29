using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.Core.Extensions;
using BH.Core.Models.Interfaces;
using BH.SDK.Models.Enum.Values;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Values;
using Unity.Mathematics;

namespace BH.Core.Models.States
{
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct Vector2State : IVector2State, IEquatable<Vector2State>
    {
        // size = 24 bytes, elements size = 21 bytes, padding = 3 bytes
        public const int ByteSize = 24;
        
        public float2 Value; // 8 bytes
        public float2 Value2; // 8 bytes
        public float Additional; // 4 bytes
        public VectorType Type; // 1 byte
        
        public static readonly Vector2State Default = new();
        
        public Vector2State(IVector2 value)
        {
            Type = value.GetModelType();
            
            switch (Type)
            {
                case VectorType.Value:
                    var vectorValue = (Vector2Value)value;
                    Value = vectorValue.ToFloat2();
                    Value2 = new float2();
                    Additional = 0f;
                    break;
                case VectorType.RandomRect:
                    var randomRect = (Vector2Rect)value;
                    Value = randomRect.MinToFloat2();
                    Value2 = randomRect.MaxToFloat2();
                    Additional = 0f;
                    break;
                case VectorType.RandomRectStep:
                    var randomRectStep = (Vector2RectStep)value;
                    Value = randomRectStep.MinToFloat2();
                    Value2 = randomRectStep.MaxToFloat2();
                    Additional = randomRectStep.Step;
                    break;
                case VectorType.RandomCircle:
                    var randomCircle = (Vector2Circle)value;
                    Value = randomCircle.CenterToFloat2();
                    Value2 = new float2();
                    Additional = randomCircle.Radius;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
        
        public Vector2State(float2 value)
        {
            Type = VectorType.Value;
            Value = value;
            Value2 = new float2();
            Additional = 0f;
        }
        public Vector2State(float2 min, float2 max)
        {
            Type = VectorType.RandomRect;
            Value = min;
            Value2 = max;
            Additional = 0f;
        }
        public Vector2State(float2 min, float2 max, float step)
        {
            Type = VectorType.RandomRectStep;
            Value = min;
            Value2 = max;
            Additional = step;
        }
        public Vector2State(float2 center, float radius)
        {
            Type = VectorType.RandomCircle;
            Value = center;
            Value2 = new float2();
            Additional = radius;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        VectorType IVector2State.GetType() => Type;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float2 IVector2State.GetValue() => Value;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float2 IVector2State.GetValue2() => Value2;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IVector2State.GetAdditional() => Additional;

        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(Vector2State other) => StateValuesEquatable.EqualsVector2(ref this, ref other);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override bool Equals(object obj) => obj is Vector2State other && Equals(other);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode() => StateValuesEquatable.GetHashCodeVector2(ref this);
    }
}