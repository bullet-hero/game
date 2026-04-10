using System;
using BHSDK.Models.Enum.Values;
using BHSDK.Models.Values;
using Core.Extensions;
using Unity.Mathematics;

namespace Core.Models.Values
{
    public struct AlignmentInstance
    {
        public readonly VectorType Type;
        public float2 Value;
        public float2 Value2;
        public float Additional;

        public static readonly float2 TopLeft =      new(0.0f, 1.0f);
        public static readonly float2 TopCenter =    new(0.5f, 1.0f);
        public static readonly float2 TopRight =     new(1.0f, 1.0f);
        public static readonly float2 MiddleLeft =   new(0.0f, 0.5f);
        public static readonly float2 MiddleCenter = new(0.5f, 0.5f);
        public static readonly float2 MiddleRight =  new(1.0f, 0.5f);
        public static readonly float2 BottomLeft =   new(0.0f, 0.0f);
        public static readonly float2 BottomCenter = new(0.5f, 0.0f);
        public static readonly float2 BottomRight =  new(1.0f, 0.0f);
        
        public AlignmentInstance(Alignment alignment)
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
    }
}