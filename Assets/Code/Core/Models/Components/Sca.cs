using System;
using BHSDK.Models.Enum;
using BHSDK.Models.Enum.Values;
using BHSDK.Models.Interfaces.Components;
using BHSDK.Models.Interfaces.Values;

namespace BH.Core.Models.Components
{
    public struct Sca
    {
        public int Frame;
        public float X;
        public float Y;
        public float X2;
        public float Y2;
        public float Additional;
        public VectorType Type;
        public EaseType Ease;

        public Sca(ISca sca)
        {
            Frame = sca.Frame;
            Type = sca.Vector.Type;
            Ease = sca.Ease;

            switch (sca.Vector.Type)
            {
                case VectorType.Value:
                    var vectorValue = (IVectorValue)sca.Vector;
                    X = vectorValue.X;
                    Y = vectorValue.Y;
                    X2 = 0f;
                    Y2 = 0f;
                    Additional = 0f;
                    break;
                case VectorType.RandomRect:
                    var vectorRandomRect = (IVectorRect)sca.Vector;
                    X = vectorRandomRect.MinX;
                    Y = vectorRandomRect.MinY;
                    X2 = vectorRandomRect.MaxX;
                    Y2 = vectorRandomRect.MaxY;
                    Additional = 0f;
                    break;
                case VectorType.RandomRectStep:
                    var vectorRandomRectStep = (IVectorRectStep)sca.Vector;
                    X = vectorRandomRectStep.MinX;
                    Y = vectorRandomRectStep.MinY;
                    X2 = vectorRandomRectStep.MaxX;
                    Y2 = vectorRandomRectStep.MaxY;
                    Additional = vectorRandomRectStep.Step;
                    break;
                case VectorType.RandomCircle:
                    var vectorRandomCircle = (IVectorCircle)sca.Vector;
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

        public Sca(int frame, VectorType type, EaseType ease, 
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