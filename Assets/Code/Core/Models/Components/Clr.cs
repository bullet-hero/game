using System;
using BHSDK.Models.Enum;
using BHSDK.Models.Enum.Values;
using BHSDK.Models.Interfaces.Components;
using BHSDK.Models.Interfaces.Values;

namespace BH.Core.Models.Components
{
    public struct Clr
    {
        public int Frame;
        public byte R;
        public byte G;
        public byte B;
        public byte A;
        public byte R2;
        public byte G2;
        public byte B2;
        public byte A2;
        public ColorType Type;
        public EaseType Ease;

        public Clr(IClr clr)
        {
            Frame = clr.Frame;
            Type = clr.Color.Type;
            Ease = clr.Ease;

            switch (clr.Color.Type)
            {
                case ColorType.Value:
                    var colorValue = (IColorValue)clr.Color;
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
                    var colorRandomMinMax = (IColorMinMax)clr.Color;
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

        public Clr(int frame, ColorType type, EaseType ease, 
            byte r, byte g, byte b, byte a, byte r2, byte g2, byte b2, byte a2)
        {
            Frame = frame;
            R = r;
            G = g;
            B = b;
            A = a;
            R2 = r2;
            G2 = g2;
            B2 = b2;
            A2 = a2;
            Type = type;
            Ease = ease;
        }
    }
}