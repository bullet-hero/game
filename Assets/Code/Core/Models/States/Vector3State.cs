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
    public struct Vector3State : IVector3State, IEquatable<Vector3State>
    {
        // size = 32 bytes, elements size = 29 bytes, padding = 3 bytes
        public const int ByteSize = 32;
        
        public float3 Value; // 12 bytes
        public float Additional; // 4 bytes
        public float3 Value2; // 12 bytes
        public VectorType Type; // 1 byte
        
        public static readonly Vector3State Default = new();
        
        public Vector3State(IVector3 value)
        {
            Type = value.GetModelType();
            
            switch (Type)
            {
                case VectorType.Value:
                    var vectorValue = (Vector3Value)value;
                    Value = vectorValue.ToFloat3();
                    Value2 = new float3();
                    Additional = 0f;
                    break;
                case VectorType.RandomRect:
                    var randomRect = (Vector3Rect)value;
                    Value = randomRect.MinToFloat3();
                    Value2 = randomRect.MaxToFloat3();
                    Additional = 0f;
                    break;
                case VectorType.RandomRectStep:
                    var randomRectStep = (Vector3RectStep)value;
                    Value = randomRectStep.MinToFloat3();
                    Value2 = randomRectStep.MaxToFloat3();
                    Additional = randomRectStep.Step;
                    break;
                case VectorType.RandomCircle:
                    var randomCircle = (Vector3Circle)value;
                    Value = randomCircle.CenterToFloat3();
                    Value2 = new float3();
                    Additional = randomCircle.Radius;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
        
        public Vector3State(float3 value)
        {
            Type = VectorType.Value;
            Value = value;
            Value2 = new float3();
            Additional = 0f;
        }
        public Vector3State(float3 min, float3 max)
        {
            Type = VectorType.RandomRect;
            Value = min;
            Value2 = max;
            Additional = 0f;
        }
        public Vector3State(float3 min, float3 max, float step)
        {
            Type = VectorType.RandomRectStep;
            Value = min;
            Value2 = max;
            Additional = step;
        }
        public Vector3State(float3 center, float radius)
        {
            Type = VectorType.RandomCircle;
            Value = center;
            Value2 = new float3();
            Additional = radius;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        VectorType IVector3State.GetType() => Type;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float3 IVector3State.GetValue() => Value;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float3 IVector3State.GetValue2() => Value2;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IVector3State.GetAdditional() => Additional;

        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(Vector3State other) => StateValuesEquatable.EqualsVector3(ref this, ref other);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override bool Equals(object obj) => obj is Vector3State other && Equals(other);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode() => StateValuesEquatable.GetHashCodeVector3(ref this);
    }
}