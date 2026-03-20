using System;
using BHSDK.Models.Components;
using BHSDK.Models.Enum;
using BHSDK.Models.Enum.Values;
using BHSDK.Models.Values;

namespace BH.Core.Models.Components
{
    public struct ZoomGame
    {
        public int Frame;
        public float Value;
        public float Value2;
        public float Value3;
        public FloatType Type;
        public EaseType Ease;

        public ZoomGame(Zoom zoom)
        {
            Frame = zoom.Frame;
            Type = zoom.Size.Type;
            Ease = zoom.Ease;

            switch (zoom.Size.Type)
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

        public ZoomGame(int frame, FloatType type, EaseType ease,
            float value, float value2, float value3)
        {
            Frame = frame;
            Value = value;
            Value2 = value2;
            Value3 = value3;
            Type = type;
            Ease = ease;
        }
    }
}