using System;
using BH.Shared.Utils;
using BHSDK.Models.Components;
using BHSDK.Models.Enum;
using BHSDK.Models.Enum.Values;
using BHSDK.Models.Values;
using Core.Extensions;
using Core.Models.Interfaces;
using Core.Models.Values;
using Unity.Mathematics;

namespace Core.Models.Keyframes
{
    public struct PosInstance : IKeyframeInstance
    {
        public int Frame;
        public float Time;
        public EaseType Ease;
        
        public readonly VectorType Type;
        public float2 Value;
        public float2 Value2;
        public float Additional;
        public AlignmentInstance Anchor;
        
        public static readonly float2 Default = new(0f, 0f);
        public int GetFrame() => Frame;
        public float GetTime() => Time;
        public EaseType GetEase() => Ease;
        
        public PosInstance(Pos pos, int framerate)
        {
            Frame = pos.Frame;
            Time = FrameUtils.ToTime(Frame, framerate);
            Ease = pos.Ease;
            Type = pos.Vector2.GetModelType();
            
            Anchor = new AlignmentInstance(pos.Anchor);
            switch (Type)
            {
                case VectorType.Value:
                    var value = (Vector2Value)pos.Vector2;
                    Value = value.ToFloat2();
                    Value2 = math.float2(0f);
                    Additional = 0f;
                    break;
                case VectorType.RandomRect:
                    var randomRect = (Vector2Rect)pos.Vector2;
                    Value = randomRect.MinToFloat2();
                    Value2 = randomRect.MaxToFloat2();
                    Additional = 0f;
                    break;
                case VectorType.RandomRectStep:
                    var randomRectStep = (Vector2RectStep)pos.Vector2;
                    Value = randomRectStep.MinToFloat2();
                    Value2 = randomRectStep.MaxToFloat2();
                    Additional = randomRectStep.Step;
                    break;
                case VectorType.RandomCircle:
                    var randomCircle = (Vector2Circle)pos.Vector2;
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