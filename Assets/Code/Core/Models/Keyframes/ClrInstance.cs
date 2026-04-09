using System;
using BH.Shared;
using BH.Shared.Utils;
using BHSDK.Models.Components;
using BHSDK.Models.Enum;
using BHSDK.Models.Enum.Values;
using BHSDK.Models.Values;
using Core.Extensions;
using Core.Models.Interfaces;
using Unity.Mathematics;

namespace Core.Models.Keyframes
{
    public struct ClrInstance : IKeyframeInstance
    {
        public int Frame;
        public float Time;
        public EaseType Ease;
        
        public readonly ColorType Type;
        public float4 Value;
        public float4 Value2;
        public int Additional;

        public static readonly float4 Default = color.white;
        public int GetFrame() => Frame;
        public float GetTime() => Time;
        public EaseType GetEase() => Ease;

        public ClrInstance(Clr clr, int framerate)
        {
            Frame = clr.Frame;
            Time = FrameUtils.ToTime(Frame, framerate);
            Type = clr.Color.GetModelType();
            Ease = clr.Ease;

            switch (Type)
            {
                case ColorType.Value:
                    var value = (ColorValue)clr.Color;
                    Value = value.ToFloat4();
                    Value2 = math.float4(0f);
                    Additional = 0;
                    break;
                case ColorType.ThemeRef:
                    var themeRef = (ColorThemeRef)clr.Color;
                    Value = math.float4(0f);
                    Value2 = math.float4(0f);
                    Additional = themeRef.ThemeIndex.Value;
                    break;
                case ColorType.RandomMinMax:
                    var randomMinMax = (ColorMinMax)clr.Color;
                    Value = randomMinMax.MinToFloat4();
                    Value2 = randomMinMax.MaxToFloat4();
                    Additional = 0;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
    }
}