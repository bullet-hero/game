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
        public byte R, G, B, A;
        public byte R2, G2, B2, A2;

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
                    R = (byte)(colorValue.R * 255);
                    G = (byte)(colorValue.G * 255);
                    B = (byte)(colorValue.B * 255);
                    A = (byte)(colorValue.A * 255);
                    R2 = 0;
                    G2 = 0;
                    B2 = 0;
                    A2 = 0;
                    break;
                case ColorType.RandomMinMax:
                    var colorRandomMinMax = (ColorMinMax)clr.Color;
                    R = (byte)(colorRandomMinMax.MinR * 255);
                    G = (byte)(colorRandomMinMax.MinG * 255);
                    B = (byte)(colorRandomMinMax.MinB * 255);
                    A = (byte)(colorRandomMinMax.MinA * 255);
                    R2 = (byte)(colorRandomMinMax.MaxR * 255);
                    G2 = (byte)(colorRandomMinMax.MaxG * 255);
                    B2 = (byte)(colorRandomMinMax.MaxB * 255);
                    A2 = (byte)(colorRandomMinMax.MaxA * 255);
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
    }
}