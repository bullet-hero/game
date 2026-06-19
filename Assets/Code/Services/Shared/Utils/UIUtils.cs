using System;
using UnityEngine;

namespace BH.Services.Shared.Utils
{
    public static class UIUtils
    {
        public static long CalculateIntDragSensitivity(long value)
        {
            return (long) CalculateIntDragSensitivity((double) value);
        }
        public static ulong CalculateIntDragSensitivity(ulong value)
        {
            return (ulong) CalculateIntDragSensitivity((double) value);
        }
        public static double CalculateIntDragSensitivity(double value)
        {
            return Math.Max(1.0, Math.Pow(Math.Abs(value), 0.5) * 0.029999999329447746);
        }
        public static double CalculateFloatDragSensitivity(double value)
        {
            return double.IsInfinity(value) || double.IsNaN(value) ? 0.0 : Math.Max(1.0, Math.Pow(Math.Abs(value), 0.5)) * 0.029999999329447746;
        }
        public static float Acceleration(bool shiftPressed, bool altPressed)
        {
            return (float) ((shiftPressed ? 4.0 : 1.0) * (altPressed ? 0.25 : 1.0));
        }
        
        private static bool _sUseYSign;
        public static float NiceDelta(Vector2 deviceDelta, float acceleration)
        {
            deviceDelta.y = -deviceDelta.y;
            if (Mathf.Abs(Mathf.Abs(deviceDelta.x) - Mathf.Abs(deviceDelta.y))
                / (double)Mathf.Max(Mathf.Abs(deviceDelta.x), Mathf.Abs(deviceDelta.y)) > 0.10000000149011612)
            {
                _sUseYSign = Mathf.Abs(deviceDelta.x) <= (double) Mathf.Abs(deviceDelta.y);
            }
            return _sUseYSign ? Mathf.Sign(deviceDelta.y) * deviceDelta.magnitude * acceleration
                : Mathf.Sign(deviceDelta.x) * deviceDelta.magnitude * acceleration;
        }
        public static int ClampToInt(long value)
        {
            if (value < int.MinValue)
                return int.MinValue;
            return value > int.MaxValue ? int.MaxValue : (int)value;
        }
        public static float ClampToFloat(double value)
        {
            if (double.IsPositiveInfinity(value))
                return float.PositiveInfinity;
            if (double.IsNegativeInfinity(value))
                return float.NegativeInfinity;
            if (value < -3.4028234663852886E+38)
                return float.MinValue;
            return value > 3.4028234663852886E+38 ? float.MaxValue : (float) value;
        }
        
        public static float RoundBasedOnMinimumDifference(float valueToRound, float minDifference)
        {
            return minDifference == 0.0 ? DiscardLeastSignificantDecimal(valueToRound)
                : (float) Math.Round(valueToRound, GetNumberOfDecimalsForMinimumDifference(minDifference), MidpointRounding.AwayFromZero);
        }
        public static double RoundBasedOnMinimumDifference(double valueToRound, double minDifference)
        {
            return minDifference == 0.0 ? DiscardLeastSignificantDecimal(valueToRound)
                : Math.Round(valueToRound, GetNumberOfDecimalsForMinimumDifference(minDifference), MidpointRounding.AwayFromZero);
        }
        
        public static float DiscardLeastSignificantDecimal(float v)
        {
            int digits = Mathf.Clamp((int) (5.0 - (double) Mathf.Log10(Mathf.Abs(v))), 0, 15);
            return (float) Math.Round((double) v, digits, MidpointRounding.AwayFromZero);
        }
        public static double DiscardLeastSignificantDecimal(double v)
        {
            int digits = Math.Max(0, (int) (5.0 - Math.Log10(Math.Abs(v))));
            try
            {
                return Math.Round(v, digits);
            }
            catch (ArgumentOutOfRangeException ex)
            {
                return 0.0;
            }
        }
        
        public static int GetNumberOfDecimalsForMinimumDifference(float minDifference)
        {
            return Mathf.Clamp(-Mathf.FloorToInt(Mathf.Log10(Mathf.Abs(minDifference))), 0, 15);
        }
        public static int GetNumberOfDecimalsForMinimumDifference(double minDifference)
        {
            return (int) Math.Max(0.0, -Math.Floor(Math.Log10(Math.Abs(minDifference))));
        }
    }
}