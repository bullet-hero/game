using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.Core.Extensions;
using BH.Core.Models.Interfaces;
using BH.SDK.Models.Enum.Values;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Values;
using Unity.Mathematics;
using UnityEngine.Serialization;

namespace BH.Core.Models.States
{
    [Serializable]
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct Vector2State : IVector2State, IEquatable<Vector2State>
    {
        // size = 24 bytes, elements size = 21 bytes, padding = 3 bytes
        public const int ByteSize = 24;
        
        [FormerlySerializedAs("Value1")]
        public float2 value; // 8 bytes
        [FormerlySerializedAs("Value2")]
        public float2 value2; // 8 bytes
        [FormerlySerializedAs("Additional")]
        public float additional; // 4 bytes
        [FormerlySerializedAs("Type")]
        public VectorType type; // 1 byte
        
        public static readonly Vector2State Default = new();
        
        public Vector2State(IVector2 value)
        {
            type = value.GetModelType();
            
            switch (type)
            {
                case VectorType.Value:
                    var vectorValue = (Vector2Value)value;
                    this.value = vectorValue.ToFloat2();
                    value2 = new float2();
                    additional = 0f;
                    break;
                case VectorType.RandomRect:
                    var randomRect = (Vector2Rect)value;
                    this.value = randomRect.MinToFloat2();
                    value2 = randomRect.MaxToFloat2();
                    additional = 0f;
                    break;
                case VectorType.RandomRectStep:
                    var randomRectStep = (Vector2RectStep)value;
                    this.value = randomRectStep.MinToFloat2();
                    value2 = randomRectStep.MaxToFloat2();
                    additional = randomRectStep.Step;
                    break;
                case VectorType.RandomCircle:
                    var randomCircle = (Vector2Circle)value;
                    this.value = randomCircle.CenterToFloat2();
                    value2 = new float2();
                    additional = randomCircle.Radius;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
        
        public Vector2State(float2 value)
        {
            type = VectorType.Value;
            this.value = value;
            value2 = new float2();
            additional = 0f;
        }
        public Vector2State(float2 min, float2 max)
        {
            type = VectorType.RandomRect;
            value = min;
            value2 = max;
            additional = 0f;
        }
        public Vector2State(float2 min, float2 max, float step)
        {
            type = VectorType.RandomRectStep;
            value = min;
            value2 = max;
            additional = step;
        }
        public Vector2State(float2 center, float radius)
        {
            type = VectorType.RandomCircle;
            value = center;
            value2 = new float2();
            additional = radius;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        VectorType IVector2State.GetType() => type;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float2 IVector2State.GetValue() => value;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float2 IVector2State.GetValue2() => value2;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IVector2State.GetAdditional() => additional;

        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(Vector2State other) => StateValuesEquatable.EqualsVector2(ref this, ref other);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override bool Equals(object obj) => obj is Vector2State other && Equals(other);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode() => StateValuesEquatable.GetHashCodeVector2(ref this);
    }
}