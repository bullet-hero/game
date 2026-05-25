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

        public static readonly float2 TopLeft =      new(0.0f, 1.0f);
        public static readonly float2 TopCenter =    new(0.5f, 1.0f);
        public static readonly float2 TopRight =     new(1.0f, 1.0f);
        public static readonly float2 MiddleLeft =   new(0.0f, 0.5f);
        public static readonly float2 MiddleCenter = new(0.5f, 0.5f);
        public static readonly float2 MiddleRight =  new(1.0f, 0.5f);
        public static readonly float2 BottomLeft =   new(0.0f, 0.0f);
        public static readonly float2 BottomCenter = new(0.5f, 0.0f);
        public static readonly float2 BottomRight =  new(1.0f, 0.0f);
        
        public static readonly AlignmentState TopLeftState =      new() { Value = TopLeft };
        public static readonly AlignmentState TopCenterState =    new() { Value = TopCenter };
        public static readonly AlignmentState TopRightState =     new() { Value = TopRight };
        public static readonly AlignmentState MiddleLeftState =   new() { Value = MiddleLeft };
        public static readonly AlignmentState MiddleCenterState = new() { Value = MiddleCenter };
        public static readonly AlignmentState MiddleRightState =  new() { Value = MiddleRight };
        public static readonly AlignmentState BottomLeftState =   new() { Value = BottomLeft };
        public static readonly AlignmentState BottomCenterState = new() { Value = BottomCenter };
        public static readonly AlignmentState BottomRightState =  new() { Value = BottomRight };
        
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