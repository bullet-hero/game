using System;
using BHSDK.Models.Components;
using BHSDK.Models.Enum;
using BHSDK.Models.Enum.Values;
using BHSDK.Models.Values;

namespace BH.Core.Models.Components
{
    public struct RotGame
    {
        public int Frame;
        public float Value;
        public float Value2;
        public float Value3;
        public FloatType Type;
        public EaseType Ease;
        
        public RotGame(Rot rot)
        {
            Frame = rot.Frame;
            Type = rot.Angle.Type;
            Ease = rot.Ease;

            switch (rot.Angle.Type)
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

        public RotGame(int frame, FloatType type, EaseType ease, float value, float value2, float value3)
        {
            Frame = frame;
            Type = type;
            Ease = ease;
            
            Value = value;
            Value2 = value2;
            Value3 = value3;
        }
    }
}