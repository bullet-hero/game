using System;
using BHSDK.Models.Components;
using BHSDK.Models.Enum;
using BHSDK.Models.Enum.Values;
using BHSDK.Models.Values;

namespace BH.Core.Models.Components
{
    public struct PosGame
    {
        public int Frame;
        public float X;
        public float Y;
        public float X2;
        public float Y2;
        public float Additional;
        public VectorType Type;
        public EaseType Ease;
        public Anchor Anchor;

        public PosGame(Pos pos)
        {
            Frame = pos.Frame;
            Type = pos.Vector2.Type;
            Ease = pos.Ease;
            Anchor = pos.Anchor;
            
            switch (pos.Vector2.Type)
            {
                case VectorType.Value:
                    var vectorValue = (Vector2Value)pos.Vector2;
                    X = vectorValue.X;
                    Y = vectorValue.Y;
                    X2 = 0f;
                    Y2 = 0f;
                    Additional = 0f;
                    break;
                case VectorType.RandomRect:
                    var vectorRandomRect = (Vector2Rect)pos.Vector2;
                    X = vectorRandomRect.MinX;
                    Y = vectorRandomRect.MinY;
                    X2 = vectorRandomRect.MaxX;
                    Y2 = vectorRandomRect.MaxY;
                    Additional = 0f;
                    break;
                case VectorType.RandomRectStep:
                    var vectorRandomRectStep = (Vector2RectStep)pos.Vector2;
                    X = vectorRandomRectStep.MinX;
                    Y = vectorRandomRectStep.MinY;
                    X2 = vectorRandomRectStep.MaxX;
                    Y2 = vectorRandomRectStep.MaxY;
                    Additional = vectorRandomRectStep.Step;
                    break;
                case VectorType.RandomCircle:
                    var vectorRandomCircle = (Vector2Circle)pos.Vector2;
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

        public PosGame(int frame, VectorType type, EaseType ease, Anchor anchor,
            float x, float y, float x2, float y2, float additional)
        {
            Frame = frame;
            Type = type;
            Ease = ease;
            Anchor = anchor;
            
            X = x;
            Y = y;
            X2 = x2;
            Y2 = y2;
            Additional = additional;
        }
    }
}