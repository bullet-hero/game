using System;
using BH.Shared.Utils;
using BHSDK.Models.Components;
using BHSDK.Models.Enum;
using BHSDK.Models.Enum.Values;
using BHSDK.Models.Values;

namespace Core.Models.Components
{
    public struct PosInstance : IKeyframeInstance
    {
        public int Frame;
        public float Time;
        public EaseType Ease;
        
        public readonly VectorType Type;
        public float X;
        public float Y;
        public float X2;
        public float Y2;
        public float Additional;
        public Anchor Anchor;
        
        public int GetFrame() => Frame;
        public float GetTime() => Time;
        public EaseType GetEase() => Ease;
        
        public PosInstance(Pos pos, int framerate)
        {
            Frame = pos.Frame;
            Time = FrameUtils.ToTime(Frame, framerate);
            Ease = pos.Ease;
            Type = pos.Vector2.GetModelType();
            
            Anchor = pos.Anchor;
            switch (Type)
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
    }
}