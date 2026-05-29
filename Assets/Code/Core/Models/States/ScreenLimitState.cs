using System;
using System.Runtime.InteropServices;
using BH.SDK.Models.Enum.Values;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Values;

namespace BH.Core.Models.States
{
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct ScreenLimitState
    {
        // size = 16 bytes, elements size = 9 bytes, padding = 7 bytes
        public const int ByteSize = 16;

        public float Value; // 4 bytes
        public float Value2; // 4 bytes
        public ScreenLimitType Type; // 1 byte
        
        public bool HasLimit => Type != ScreenLimitType.None;

        public ScreenLimitState(IScreenLimit screenLimit)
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