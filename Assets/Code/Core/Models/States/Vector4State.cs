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
    public struct Vector4State : IVector4State, IEquatable<Vector4State>
    {
        // size = 40 bytes, elements size = 37 bytes, padding = 3 bytes
        public const int ByteSize = 40;
        
        [FormerlySerializedAs("Value1")]
        public float4 value; // 16 bytes
        [FormerlySerializedAs("Value2")]
        public float4 value2; // 16 bytes
        [FormerlySerializedAs("Additional")]
        public float additional; // 4 bytes
        [FormerlySerializedAs("Type")]
        public VectorType type; // 1 byte
        
        public static readonly Vector4State Default = new();
        
        public Vector4State(IVector4 value)
        {
            type = value.GetModelType();
            
            switch (type)
            {
                case VectorType.Value:
                    var vectorValue = (Vector4Value)value;
                    this.value = vectorValue.ToFloat4();
                    value2 = new float4();
                    additional = 0f;
                    break;
                case VectorType.RandomRect:
                    var randomRect = (Vector4Rect)value;
                    this.value = randomRect.MinToFloat4();
                    value2 = randomRect.MaxToFloat4();
                    additional = 0f;
                    break;
                case VectorType.RandomRectStep:
                    var randomRectStep = (Vector4RectStep)value;
                    this.value = randomRectStep.MinToFloat4();
                    value2 = randomRectStep.MaxToFloat4();
                    additional = randomRectStep.Step;
                    break;
                case VectorType.RandomCircle:
                    var randomCircle = (Vector4Circle)value;
                    this.value = randomCircle.CenterToFloat4();
                    value2 = new float4();
                    additional = randomCircle.Radius;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
        
        public Vector4State(float4 value)
        {
            type = VectorType.Value;
            this.value = value;
            value2 = new float4();
            additional = 0f;
        }
        public Vector4State(float4 min, float4 max)
        {
            type = VectorType.RandomRect;
            value = min;
            value2 = max;
            additional = 0f;
        }
        public Vector4State(float4 min, float4 max, float step)
        {
            type = VectorType.RandomRectStep;
            value = min;
            value2 = max;
            additional = step;
        }
        public Vector4State(float4 center, float radius)
        {
            type = VectorType.RandomCircle;
            value = center;
            value2 = new float4();
            additional = radius;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        VectorType IVector4State.GetType() => type;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float4 IVector4State.GetValue() => value;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float4 IVector4State.GetValue2() => value2;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IVector4State.GetAdditional() => additional;

        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(Vector4State other) => StateValuesEquatable.EqualsVector4(ref this, ref other);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override bool Equals(object obj) => obj is Vector4State other && Equals(other);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode() => StateValuesEquatable.GetHashCodeVector4(ref this);
    }
}