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
    public struct Vector3State : IVector3State, IEquatable<Vector3State>
    {
        [FormerlySerializedAs("Value1")]
        public float3 value;
        [FormerlySerializedAs("Additional")]
        public float additional;
        [FormerlySerializedAs("Value2")]
        public float3 value2;
        [FormerlySerializedAs("Type")]
        public VectorType type;
        
        public static readonly Vector3State Default = new();
        
        public Vector3State(IVector3 value)
        {
            type = value.GetModelType();
            
            switch (type)
            {
                case VectorType.Value:
                    var vectorValue = (Vector3Value)value;
                    this.value = vectorValue.ToFloat3();
                    value2 = new float3();
                    additional = 0f;
                    break;
                case VectorType.RandomRect:
                    var randomRect = (Vector3Rect)value;
                    this.value = randomRect.MinToFloat3();
                    value2 = randomRect.MaxToFloat3();
                    additional = 0f;
                    break;
                case VectorType.RandomRectStep:
                    var randomRectStep = (Vector3RectStep)value;
                    this.value = randomRectStep.MinToFloat3();
                    value2 = randomRectStep.MaxToFloat3();
                    additional = randomRectStep.Step;
                    break;
                case VectorType.RandomRectUniform:
                    var randomRectUniform = (Vector3RectUniform)value;
                    this.value = randomRectUniform.MinToFloat3();
                    value2 = randomRectUniform.MaxToFloat3();
                    additional = 0f;
                    break;
                case VectorType.RandomRectStepUniform:
                    var randomRectStepUniform = (Vector3RectStepUniform)value;
                    this.value = randomRectStepUniform.MinToFloat3();
                    value2 = randomRectStepUniform.MaxToFloat3();
                    additional = randomRectStepUniform.Step;
                    break;
                case VectorType.RandomCircle:
                    var randomCircle = (Vector3Circle)value;
                    this.value = randomCircle.CenterToFloat3();
                    value2 = new float3();
                    additional = randomCircle.Radius;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
        
        public Vector3State(float3 value)
        {
            type = VectorType.Value;
            this.value = value;
            value2 = new float3();
            additional = 0f;
        }
        public Vector3State(float3 min, float3 max)
        {
            type = VectorType.RandomRect;
            value = min;
            value2 = max;
            additional = 0f;
        }
        public Vector3State(float3 min, float3 max, float step)
        {
            type = VectorType.RandomRectStep;
            value = min;
            value2 = max;
            additional = step;
        }
        public Vector3State(float3 center, float radius)
        {
            type = VectorType.RandomCircle;
            value = center;
            value2 = new float3();
            additional = radius;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public VectorType GetStateType() => type;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float3 GetValue() => value;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float3 GetValue2() => value2;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetAdditional() => additional;

        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(Vector3State other) => StateValuesEquatable.EqualsVector3(ref this, ref other);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override bool Equals(object obj) => obj is Vector3State other && Equals(other);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode() => StateValuesEquatable.GetHashCodeVector3(ref this);
    }
}