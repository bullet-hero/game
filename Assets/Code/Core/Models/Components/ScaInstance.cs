using System;
using BHSDK.Models.Components;
using BHSDK.Models.Enum;
using BHSDK.Models.Enum.Values;
using BHSDK.Models.Values;

namespace Core.Models.Components
{
    public struct ScaInstance
    {
        public int Frame;
        public EaseType Ease;
        
        public readonly VectorType Type;
        public float X;
        public float Y;
        public float X2;
        public float Y2;
        public float Additional;

        public ScaInstance(Sca sca)
        {
            Frame = sca.Frame;
            Ease = sca.Ease;
            Type = sca.Vector2.GetModelType();

            switch (Type)
            {
                case VectorType.Value:
                    var vectorValue = (Vector2Value)sca.Vector2;
                    X = vectorValue.X;
                    Y = vectorValue.Y;
                    X2 = 0f;
                    Y2 = 0f;
                    Additional = 0f;
                    break;
                case VectorType.RandomRect:
                    var vectorRandomRect = (Vector2Rect)sca.Vector2;
                    X = vectorRandomRect.MinX;
                    Y = vectorRandomRect.MinY;
                    X2 = vectorRandomRect.MaxX;
                    Y2 = vectorRandomRect.MaxY;
                    Additional = 0f;
                    break;
                case VectorType.RandomRectStep:
                    var vectorRandomRectStep = (Vector2RectStep)sca.Vector2;
                    X = vectorRandomRectStep.MinX;
                    Y = vectorRandomRectStep.MinY;
                    X2 = vectorRandomRectStep.MaxX;
                    Y2 = vectorRandomRectStep.MaxY;
                    Additional = vectorRandomRectStep.Step;
                    break;
                case VectorType.RandomCircle:
                    var vectorRandomCircle = (Vector2Circle)sca.Vector2;
                    X = vectorRandomCircle.X;
                    Y = vectorRandomCircle.Y;
                    X2 = 0f;
                    Y2 = 0f;
                    Additional = vectorRandomCircle.Radius;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        public ScaInstance(int frame, VectorType type, EaseType ease, 
            float x, float y, float x2, float y2, float additional)
        {
            Frame = frame;
            Type = type;
            Ease = ease;
            
            X = x;
            Y = y;
            X2 = x2;
            Y2 = y2;
            Additional = additional;
        }
    }
}