using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BHSDK.Models.Enum.Values;
using BHSDK.Models.Interfaces.Values;
using BHSDK.Models.Values;
using BHSDK.Models.Values.Vectors;
using Core.Extensions;
using Core.Models.Interfaces;
using Unity.Mathematics;

namespace Core.Models.Values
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
                    Value2 = math.float3(0f);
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
                    Value2 = math.float3(0f);
                    Additional = randomCircle.Radius;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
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