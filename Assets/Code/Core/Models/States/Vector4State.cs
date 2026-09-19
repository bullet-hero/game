using System;
using System.Runtime.CompilerServices;
using BH.Core.Extensions;
using BH.Core.Models.Interfaces;
using BH.SDK.Models.Enums.Values;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Values;
using Unity.Mathematics;
using UnityEngine.Serialization;

namespace BH.Core.Models.States
{
    [Serializable]
    public struct Vector4State : IVector4State, IEquatable<Vector4State>
    {
        [FormerlySerializedAs("Value1")]
        public float4 value;
        [FormerlySerializedAs("Value2")]
        public float4 value2;
        [FormerlySerializedAs("Additional")]
        public float additional;
        [FormerlySerializedAs("Type")]
        public VectorType type;
        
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
                case VectorType.RandomRectUniform:
                    var randomRectUniform = (Vector4RectUniform)value;
                    this.value = randomRectUniform.MinToFloat4();
                    value2 = randomRectUniform.MaxToFloat4();
                    additional = 0f;
                    break;
                case VectorType.RandomRectStepUniform:
                    var randomRectStepUniform = (Vector4RectStepUniform)value;
                    this.value = randomRectStepUniform.MinToFloat4();
                    value2 = randomRectStepUniform.MaxToFloat4();
                    additional = randomRectStepUniform.Step;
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
        public VectorType GetStateType() => type;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float4 GetValue() => value;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float4 GetValue2() => value2;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetAdditional() => additional;

        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(Vector4State other) => StateValuesEquatable.EqualsVector4(ref this, ref other);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override bool Equals(object obj) => obj is Vector4State other && Equals(other);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode() => StateValuesEquatable.GetHashCodeVector4(ref this);
    }
}