using System;
using System.Runtime.CompilerServices;
using BH.Core.Extensions;
using BH.Core.Models.Interfaces;
using BH.SDK;
using BH.SDK.Models.Enums.Values;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Values;
using BH.Shared;
using Unity.Mathematics;
using UnityEngine.Serialization;

namespace BH.Core.Models.States
{
    [Serializable]
    public struct AlignmentState : IVector2State
    {
        [FormerlySerializedAs("Value1")]
        public float2 value1;
        [FormerlySerializedAs("Value2")]
        public float2 value2;
        [FormerlySerializedAs("Additional")]
        public float additional;
        [FormerlySerializedAs("Type")]
        public VectorType type;
        
        public static readonly AlignmentState LeftBottomState =   new() { value1 = alignment.left_bottom };
        public static readonly AlignmentState LeftMiddleState =   new() { value1 = alignment.left_middle };
        public static readonly AlignmentState LeftTopState =      new() { value1 = alignment.left_top };
        public static readonly AlignmentState CenterBottomState = new() { value1 = alignment.center_bottom };
        public static readonly AlignmentState CenterMiddleState = new() { value1 = alignment.center_middle };
        public static readonly AlignmentState CenterTopState =    new() { value1 = alignment.center_top };
        public static readonly AlignmentState RightBottomState =  new() { value1 = alignment.right_bottom };
        public static readonly AlignmentState RightMiddleState =  new() { value1 = alignment.right_middle };
        public static readonly AlignmentState RightTopState =     new() { value1 = alignment.right_top };
        public static readonly AlignmentState DefaultState =      new() { value1 = alignment.center_middle };

        public AlignmentState(Alignment alignment) : this(alignment.Value) { }
        
        public AlignmentState(IVector2 value)
        {
            type = value.GetModelType();
            switch (type)
            {
                case VectorType.Value:
                    var valueValue = (Vector2Value)value;
                    value1 = valueValue.ToFloat2();
                    value2 = math.float2(0f);
                    additional = 0f;
                    break;
                case VectorType.RandomRect:
                    var randomRect = (Vector2Rect)value;
                    value1 = randomRect.MinToFloat2();
                    value2 = randomRect.MaxToFloat2();
                    additional = 0f;
                    break;
                case VectorType.RandomRectStep:
                    var randomRectStep = (Vector2RectStep)value;
                    value1 = randomRectStep.MinToFloat2();
                    value2 = randomRectStep.MaxToFloat2();
                    additional = randomRectStep.Step;
                    break;
                case VectorType.RandomRectUniform:
                    var randomRectUniform = (Vector2RectUniform)value;
                    value1 = randomRectUniform.MinToFloat2();
                    value2 = randomRectUniform.MaxToFloat2();
                    additional = 0f;
                    break;
                case VectorType.RandomRectStepUniform:
                    var randomRectStepUniform = (Vector2RectStepUniform)value;
                    value1 = randomRectStepUniform.MinToFloat2();
                    value2 = randomRectStepUniform.MaxToFloat2();
                    additional = randomRectStepUniform.Step;
                    break;
                case VectorType.RandomCircle:
                    var randomCircle = (Vector2Circle)value;
                    value1 = randomCircle.CenterToFloat2();
                    value2 = math.float2(0f);
                    additional = randomCircle.Radius;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
        public AlignmentState(float2 value1)
        {
            type = VectorType.Value;
            this.value1 = value1;
            value2 = new float2();
            additional = 0f;
        }
        public AlignmentState(float2 min, float2 max)
        {
            type = VectorType.RandomRect;
            value1 = min;
            value2 = max;
            additional = 0f;
        }
        public AlignmentState(float2 min, float2 max, float step)
        {
            type = VectorType.RandomRectStep;
            value1 = min;
            value2 = max;
            additional = step;
        }
        public AlignmentState(float2 center, float radius)
        {
            type = VectorType.RandomCircle;
            value1 = center;
            value2 = new float2();
            additional = radius;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public VectorType GetStateType() => type;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float2 GetValue() => value1;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float2 GetValue2() => value2;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetAdditional() => additional;
    }
}