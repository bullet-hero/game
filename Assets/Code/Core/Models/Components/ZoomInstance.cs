using System;
using BH.Shared.Utils;
using BHSDK.Models.Components;
using BHSDK.Models.Enum;
using BHSDK.Models.Enum.Values;
using BHSDK.Models.Values;

namespace Core.Models.Components
{
    public struct ZoomInstance : IKeyframeInstance
    {
        public int Frame;
        public float Time;
        public EaseType Ease;
        
        public readonly FloatType Type;
        public float Value;
        public float Value2;
        public float Value3;
        
        public int GetFrame() => Frame;
        public float GetTime() => Time;
        public EaseType GetEase() => Ease;

        public ZoomInstance(Zoom zoom, int framerate)
        {
            Frame = zoom.Frame;
            Time = FrameUtils.ToTime(Frame, framerate);
            Ease = zoom.Ease;
            Type = zoom.Size.GetModelType();

            switch (Type)
            {
                case FloatType.Value:
                    var angleValue = (FloatValue)zoom.Size;
                    Value = angleValue.Value;
                    Value2 = 0f;
                    Value3 = 0f;
                    break;
                case FloatType.RandomMinMax:
                    var angleRandomMinMax = (FloatMinMax)zoom.Size;
                    Value = angleRandomMinMax.Min;
                    Value2 = angleRandomMinMax.Max;
                    Value3 = 0f;
                    break;
                case FloatType.RandomMinMaxStep:
                    var angleRandomMinMaxStep = (FloatMinMaxStep)zoom.Size;
                    Value = angleRandomMinMaxStep.Min;
                    Value2 = angleRandomMinMaxStep.Max;
                    Value3 = angleRandomMinMaxStep.Step;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
    }
}