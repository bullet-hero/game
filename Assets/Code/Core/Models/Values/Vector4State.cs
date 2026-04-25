using System;
using System.Linq;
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
    public struct Vector4State : IVector4State, IEquatable<Vector4State>
    {
        // size = 40 bytes, elements size = 37 bytes, padding = 3 bytes
        public const int ByteSize = 40;
        
        public float4 Value; // 16 bytes
        public float4 Value2; // 16 bytes
        public float Additional; // 4 bytes
        public VectorType Type; // 1 byte
        
        public static readonly Vector4State Default = new();
        
        public Vector4State(IVector4 value)
        {
            Type = value.GetModelType();
            
            switch (Type)
            {
                case VectorType.Value:
                    var vectorValue = (Vector4Value)value;
                    Value = vectorValue.ToFloat4();
                    Value2 = math.float4(0f);
                    Additional = 0f;
                    break;
                case VectorType.RandomRect:
                    var randomRect = (Vector4Rect)value;
                    Value = randomRect.MinToFloat4();
                    Value2 = randomRect.MaxToFloat4();
                    Additional = 0f;
                    break;
                case VectorType.RandomRectStep:
                    var randomRectStep = (Vector4RectStep)value;
                    Value = randomRectStep.MinToFloat4();
                    Value2 = randomRectStep.MaxToFloat4();
                    Additional = randomRectStep.Step;
                    break;
                case VectorType.RandomCircle:
                    var randomCircle = (Vector4Circle)value;
                    Value = randomCircle.CenterToFloat4();
                    Value2 = math.float4(0f);
                    Additional = randomCircle.Radius;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        VectorType IVector4State.GetType() => Type;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float4 IVector4State.GetValue() => Value;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float4 IVector4State.GetValue2() => Value2;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IVector4State.GetAdditional() => Additional;

        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(Vector4State other) => StateValuesEquatable.EqualsVector4(ref this, ref other);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override bool Equals(object obj) => obj is Vector4State other && Equals(other);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode() => StateValuesEquatable.GetHashCodeVector4(ref this);
    }
}