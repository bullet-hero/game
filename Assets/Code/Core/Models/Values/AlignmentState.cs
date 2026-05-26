using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.Core.Extensions;
using BH.Core.Models.Interfaces;
using BH.SDK.Models.Enum.Values;
using BH.SDK.Models.Values;
using Unity.Mathematics;

namespace BH.Core.Models.Values
{
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct AlignmentState : IVector2State
    {
        // size = 24 bytes, elements size = 21 bytes, padding = 3 bytes
        public const int ByteSize = 24;
        
        public float2 Value; // 8 bytes
        public float2 Value2; // 8 bytes
        public float Additional; // 4 bytes
        public readonly VectorType Type; // 1 byte

        public static readonly float2 LeftBottom =   new(0.0f, 0.0f);
        public static readonly float2 LeftMiddle =   new(0.0f, 0.5f);
        public static readonly float2 LeftTop =      new(0.0f, 1.0f);
        public static readonly float2 CenterBottom = new(0.5f, 0.0f);
        public static readonly float2 CenterMiddle = new(0.5f, 0.5f);
        public static readonly float2 CenterTop =    new(0.5f, 1.0f);
        public static readonly float2 RightBottom =  new(1.0f, 0.0f);
        public static readonly float2 RightMiddle =  new(1.0f, 0.5f);
        public static readonly float2 RightTop =     new(1.0f, 1.0f);
        public static readonly float2 Default =      CenterMiddle;
        
        public static readonly AlignmentState LeftBottomState =   new() { Value = LeftBottom };
        public static readonly AlignmentState LeftMiddleState =   new() { Value = LeftMiddle };
        public static readonly AlignmentState LeftTopState =      new() { Value = LeftTop };
        public static readonly AlignmentState CenterBottomState = new() { Value = CenterBottom };
        public static readonly AlignmentState CenterMiddleState = new() { Value = CenterMiddle };
        public static readonly AlignmentState CenterTopState =    new() { Value = CenterTop };
        public static readonly AlignmentState RightBottomState =  new() { Value = RightBottom };
        public static readonly AlignmentState RightMiddleState =  new() { Value = RightMiddle };
        public static readonly AlignmentState RightTopState =     new() { Value = RightTop };
        public static readonly AlignmentState DefaultState =      CenterMiddleState;
        
        public AlignmentState(Alignment alignment)
        {
            Type = alignment.Value.GetModelType();
            switch (Type)
            {
                case VectorType.Value:
                    var value = (Vector2Value)alignment.Value;
                    Value = value.ToFloat2();
                    Value2 = math.float2(0f);
                    Additional = 0f;
                    break;
                case VectorType.RandomRect:
                    var randomRect = (Vector2Rect)alignment.Value;
                    Value = randomRect.MinToFloat2();
                    Value2 = randomRect.MaxToFloat2();
                    Additional = 0f;
                    break;
                case VectorType.RandomRectStep:
                    var randomRectStep = (Vector2RectStep)alignment.Value;
                    Value = randomRectStep.MinToFloat2();
                    Value2 = randomRectStep.MaxToFloat2();
                    Additional = randomRectStep.Step;
                    break;
                case VectorType.RandomCircle:
                    var randomCircle = (Vector2Circle)alignment.Value;
                    Value = randomCircle.CenterToFloat2();
                    Value2 = math.float2(0f);
                    Additional = randomCircle.Radius;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
        public AlignmentState(float2 value)
        {
            Type = VectorType.Value;
            Value = value;
            Value2 = new float2();
            Additional = 0f;
        }
        public AlignmentState(float2 min, float2 max)
        {
            Type = VectorType.RandomRect;
            Value = min;
            Value2 = max;
            Additional = 0f;
        }
        public AlignmentState(float2 min, float2 max, float step)
        {
            Type = VectorType.RandomRectStep;
            Value = min;
            Value2 = max;
            Additional = step;
        }
        public AlignmentState(float2 center, float radius)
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
    }
}