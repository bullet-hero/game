using System;
using BH.Shared.Utils;
using BHSDK.Models.Components;
using BHSDK.Models.Enum;
using BHSDK.Models.Enum.Values;
using BHSDK.Models.Values;

namespace Core.Models.Components
{
    public struct RotInstance
    {
        public int Frame;
        public float Time;
        public EaseType Ease;
        
        public readonly FloatType Type;
        public float Value;
        public float Value2;
        public float Value3;
        
        public RotInstance(Rot rot, int framerate)
        {
            Frame = rot.Frame;
            Time = FrameUtils.ToTime(Frame, framerate);
            Ease = rot.Ease;
            Type = rot.Angle.GetModelType();

            switch (Type)
            {
                case FloatType.Value:
                    var angleValue = (FloatValue)rot.Angle;
                    Value = angleValue.Value;
                    Value2 = 0f;
                    Value3 = 0f;
                    break;
                case FloatType.RandomMinMax:
                    var angleRandomMinMax = (FloatMinMax)rot.Angle;
                    Value = angleRandomMinMax.Min;
                    Value2 = angleRandomMinMax.Max;
                    Value3 = 0f;
                    break;
                case FloatType.RandomMinMaxStep:
                    var angleRandomMinMaxStep = (FloatMinMaxStep)rot.Angle;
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