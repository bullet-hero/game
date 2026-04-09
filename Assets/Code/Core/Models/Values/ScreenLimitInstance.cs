using System;
using BHSDK.Models.Enum.Values;
using BHSDK.Models.Interfaces.Values;
using BHSDK.Models.Values;

namespace Core.Models.Values
{
    public struct ScreenLimitInstance
    {
        public readonly ScreenLimitType Type;
        public float Value;
        public float Value2;

        public bool HasLimit => Type != ScreenLimitType.None;
        
        public ScreenLimitInstance(IScreenLimit screenLimit)
        {
            Type = screenLimit.GetModelType();

            switch (Type)
            {
                case ScreenLimitType.None:
                    Value = 0f;
                    Value2 = 0f;
                    break;
                case ScreenLimitType.Fixed:
                    var fixedLimit = (ScreenLimitFixed)screenLimit;
                    Value = fixedLimit.Aspect.GetAspect();
                    Value2 = 0f;
                    break;
                case ScreenLimitType.Bounds:
                    var boundLimit = (ScreenLimitBounds)screenLimit;
                    Value = boundLimit.MinAspect.GetAspect();
                    Value2 = boundLimit.MaxAspect.GetAspect();
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
    }
}