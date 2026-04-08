using System;
using BH.Shared.Utils;
using BHSDK.Models.Components;
using BHSDK.Models.Enum;
using BHSDK.Models.Enum.Values;
using BHSDK.Models.Values;

namespace Core.Models.Components
{
    public struct ClrInstance : IKeyframeInstance
    {
        public int Frame;
        public float Time;
        public EaseType Ease;
        
        public int GetFrame() => Frame;
        public float GetTime() => Time;
        public EaseType GetEase() => Ease;
        
        public readonly ColorType Type;
        public float R, G, B, A;
        public float R2, G2, B2, A2;
        public int Additional;

        public ClrInstance(Clr clr, int framerate)
        {
            Frame = clr.Frame;
            Time = FrameUtils.ToTime(Frame, framerate);
            Type = clr.Color.GetModelType();
            Ease = clr.Ease;

            switch (Type)
            {
                case ColorType.Value:
                    var colorValue = (ColorValue)clr.Color;
                    R = colorValue.R;
                    G = colorValue.G;
                    B = colorValue.B;
                    A = colorValue.A;
                    R2 = 0f;
                    G2 = 0f;
                    B2 = 0f;
                    A2 = 0f;
                    Additional = 0;
                    break;
                case ColorType.ThemeRef:
                    var colorThemeRef = (ColorThemeRef)clr.Color;
                    R = 0f;
                    G = 0f;
                    B = 0f;
                    A = 0f;
                    R2 = 0f;
                    G2 = 0f;
                    B2 = 0f;
                    A2 = 0f;
                    Additional = colorThemeRef.ThemeIndex.Value;
                    break;
                case ColorType.RandomMinMax:
                    var colorRandomMinMax = (ColorMinMax)clr.Color;
                    R = colorRandomMinMax.MinR;
                    G = colorRandomMinMax.MinG;
                    B = colorRandomMinMax.MinB;
                    A = colorRandomMinMax.MinA;
                    R2 = colorRandomMinMax.MaxR;
                    G2 = colorRandomMinMax.MaxG;
                    B2 = colorRandomMinMax.MaxB;
                    A2 = colorRandomMinMax.MaxA;
                    Additional = 0;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
    }
}