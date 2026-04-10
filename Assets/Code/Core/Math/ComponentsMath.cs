using System;
using BH.Shared;
using BHSDK.Models.Enum;
using BHSDK.Models.Enum.Values;
using Core.Models;
using Core.Models.Keyframes;
using Core.Models.Values;
using Unity.Mathematics;
using UnityEngine;

namespace Core.Math
{
    public static class ComponentsMath
    {
        public static float2 GetPos(this PosInstance instance, ref FastNoise noise, AlignmentInstance pivot, float2 sca)
        {
            var pivotOffset = pivot.GetAlignment(ref noise, instance.Frame) * sca;
            switch (instance.Type)
            {
                case VectorType.Value:
                {
                    return pivotOffset + instance.Value;
                }
                case VectorType.RandomRect:
                {
                    var xt = noise.GetWhiteNoise_XPlus(instance.Frame, instance.Value.x, instance.Value2.x) / 2f + 0.5f;
                    var yt = noise.GetWhiteNoise_YPlus(instance.Frame, instance.Value.y, instance.Value2.y) / 2f + 0.5f;
                    var xRect = math.lerp(instance.Value.x, instance.Value2.x, xt);
                    var yRect = math.lerp(instance.Value.y, instance.Value2.y, yt);
                    return pivotOffset + new float2(xRect, yRect);
                }
                case VectorType.RandomRectStep:
                {
                    var xt = noise.GetWhiteNoise_XPlus(instance.Frame, instance.Value.x, instance.Value2.x) / 2f + 0.5f;
                    var yt = noise.GetWhiteNoise_YPlus(instance.Frame, instance.Value.y, instance.Value2.y) / 2f + 0.5f;
                    var xRect = math.lerp(instance.Value.x, instance.Value2.x, xt);
                    var yRect = math.lerp(instance.Value.y, instance.Value2.y, yt);
                    xRect = UtilsMath.ClampStep(xRect, instance.Value.x, instance.Value2.x, instance.Additional); // step
                    yRect = UtilsMath.ClampStep(yRect, instance.Value.y, instance.Value2.y, instance.Additional); // step
                    return pivotOffset + new float2(xRect, yRect);
                }
                case VectorType.RandomCircle:
                {
                    // https://www.youtube.com/watch?v=4y_nmpv-9lI
                    // Use distribution through Sqrt, because it uses one number.
                    // Not optimal, but random predicted
                    var distance = math.sqrt(noise.GetWhiteNoise_XPlus(instance.Frame, instance.Value.x, instance.Value.y)) * instance.Additional; // radius
                    var angleRadians = noise.GetWhiteNoise_YPlus(instance.Frame, instance.Value.x, instance.Value.y) * math.PI; // -PI - PI
                    
                    var circlePoint = UtilsMath.PointInCircle(instance.Value.x, instance.Value.y, angleRadians, distance);
                    return pivotOffset + circlePoint;
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }
        
        public static float2 GetPos(this PosInstance instance, ref FastNoise noise)
        {
            switch (instance.Type)
            {
                case VectorType.Value:
                {
                    return instance.Value;
                }
                case VectorType.RandomRect:
                {
                    var xt = noise.GetWhiteNoise_XPlus(instance.Frame, instance.Value.x, instance.Value2.x) / 2f + 0.5f;
                    var yt = noise.GetWhiteNoise_YPlus(instance.Frame, instance.Value.y, instance.Value2.y) / 2f + 0.5f;
                    var xRect = math.lerp(instance.Value.x, instance.Value2.x, xt);
                    var yRect = math.lerp(instance.Value.y, instance.Value2.y, yt);
                    return new float2(xRect, yRect);
                }
                case VectorType.RandomRectStep:
                {
                    var xt = noise.GetWhiteNoise_XPlus(instance.Frame, instance.Value.x, instance.Value2.x) / 2f + 0.5f;
                    var yt = noise.GetWhiteNoise_YPlus(instance.Frame, instance.Value.y, instance.Value2.y) / 2f + 0.5f;
                    var xRect = math.lerp(instance.Value.x, instance.Value2.x, xt);
                    var yRect = math.lerp(instance.Value.y, instance.Value2.y, yt);
                    xRect = UtilsMath.ClampStep(xRect, instance.Value.x, instance.Value2.x, instance.Additional); // step
                    yRect = UtilsMath.ClampStep(yRect, instance.Value.y, instance.Value2.y, instance.Additional); // step
                    return new float2(xRect, yRect);
                }
                case VectorType.RandomCircle:
                {
                    // https://www.youtube.com/watch?v=4y_nmpv-9lI
                    // Use distribution through Sqrt, because it uses one number.
                    // Not optimal, but random predicted
                    var distance = math.sqrt(noise.GetWhiteNoise_XPlus(instance.Frame, instance.Value.x, instance.Value.y)) * instance.Additional; // radius
                    var angleRadians = noise.GetWhiteNoise_YPlus(instance.Frame, instance.Value.x, instance.Value.y) * math.PI; // -PI - PI
                    
                    var circlePoint = UtilsMath.PointInCircle(instance.Value.x, instance.Value.y, angleRadians, distance);
                    return circlePoint;
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }
        
        public static float2 GetAlignment(this AlignmentInstance instance, ref FastNoise noise, int frame)
        {
            switch (instance.Type)
            {
                case VectorType.Value:
                {
                    return instance.Value;
                }
                case VectorType.RandomRect:
                {
                    var xt = noise.GetWhiteNoise_XPlus(frame, instance.Value.x, instance.Value2.x) / 2f + 0.5f;
                    var yt = noise.GetWhiteNoise_YPlus(frame, instance.Value.y, instance.Value2.y) / 2f + 0.5f;
                    var xRect = math.lerp(instance.Value.x, instance.Value2.x, xt);
                    var yRect = math.lerp(instance.Value.y, instance.Value2.y, yt);
                    return new float2(xRect, yRect);
                }
                case VectorType.RandomRectStep:
                {
                    var xt = noise.GetWhiteNoise_XPlus(frame, instance.Value.x, instance.Value2.x) / 2f + 0.5f;
                    var yt = noise.GetWhiteNoise_YPlus(frame, instance.Value.y, instance.Value2.y) / 2f + 0.5f;
                    var xRect = math.lerp(instance.Value.x, instance.Value2.x, xt);
                    var yRect = math.lerp(instance.Value.y, instance.Value2.y, yt);
                    xRect = UtilsMath.ClampStep(xRect, instance.Value.x, instance.Value2.x, instance.Additional); // step
                    yRect = UtilsMath.ClampStep(yRect, instance.Value.y, instance.Value2.y, instance.Additional); // step
                    return new float2(xRect, yRect);
                }
                case VectorType.RandomCircle:
                {
                    // https://www.youtube.com/watch?v=4y_nmpv-9lI
                    // Use distribution through Sqrt, because it uses one number.
                    // Not optimal, but random predicted
                    var distance = math.sqrt(noise.GetWhiteNoise_XPlus(frame, instance.Value.x, instance.Value.y)) * instance.Additional; // radius
                    var angleRadians = noise.GetWhiteNoise_YPlus(frame, instance.Value.x, instance.Value.y) * math.PI; // -PI - PI
                    
                    var circlePoint = UtilsMath.PointInCircle(instance.Value.x, instance.Value.y, angleRadians, distance);
                    return circlePoint;
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }
        
        public static float GetRot(this RotInstance instance, ref FastNoise noise)
        {
            switch (instance.Type)
            {
                case FloatType.Value:
                {
                    return instance.Value;
                }
                case FloatType.RandomMinMax:
                {
                    var zt = noise.GetWhiteNoise_ZPlus(instance.Frame, instance.Value, instance.Value2) / 2f + 0.5f;
                    var zRect = math.lerp(instance.Value, instance.Value2, zt);
                    return zRect;
                }
                case FloatType.RandomMinMaxStep:
                {
                    var zt = noise.GetWhiteNoise_ZPlus(instance.Frame, instance.Value, instance.Value2) / 2f + 0.5f;
                    var zRect = math.lerp(instance.Value, instance.Value2, zt);
                    zRect = UtilsMath.ClampStep(zRect, instance.Value, instance.Value2, instance.Additional); // step
                    return zRect;
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }
        
        public static float2 GetSca(this ScaInstance instance, ref FastNoise noise)
        {
            switch (instance.Type)
            {
                case VectorType.Value:
                {
                    return instance.Value;
                }
                case VectorType.RandomRect:
                {
                    var xt = noise.GetWhiteNoise_XMinus(instance.Frame, instance.Value.x, instance.Value2.x) / 2f + 0.5f;
                    var yt = noise.GetWhiteNoise_YMinus(instance.Frame, instance.Value.y, instance.Value2.y) / 2f + 0.5f;
                    var xRect = math.lerp(instance.Value.x, instance.Value2.x, xt);
                    var yRect = math.lerp(instance.Value.y, instance.Value2.y, yt);
                    return new float2(xRect, yRect);
                }
                case VectorType.RandomRectStep:
                {
                    var xt = noise.GetWhiteNoise_XMinus(instance.Frame, instance.Value.x, instance.Value2.x) / 2f + 0.5f;
                    var yt = noise.GetWhiteNoise_YMinus(instance.Frame, instance.Value.y, instance.Value2.y) / 2f + 0.5f;
                    var xRect = math.lerp(instance.Value.x, instance.Value2.x, xt);
                    var yRect = math.lerp(instance.Value.y, instance.Value2.y, yt);
                    xRect = UtilsMath.ClampStep(xRect, instance.Value.x, instance.Value2.x, instance.Additional); // step
                    yRect = UtilsMath.ClampStep(yRect, instance.Value.y, instance.Value2.y, instance.Additional); // step
                    return new float2(xRect, yRect);
                }
                case VectorType.RandomCircle:
                {
                    // https://www.youtube.com/watch?v=4y_nmpv-9lI
                    // Use distribution through Sqrt, because it uses one number.
                    // Not optimal, but random predicted
                    var distance = math.sqrt(noise.GetWhiteNoise_XMinus(instance.Frame, instance.Value.x, instance.Value.y)) * instance.Additional; // radius
                    var angleRadians = noise.GetWhiteNoise_ZMinus(instance.Frame, instance.Value.x, instance.Value.y) * math.PI; // -PI - PI
                    
                    var circlePoint = UtilsMath.PointInCircle(instance.Value.x, instance.Value.y, angleRadians, distance);
                    return circlePoint;
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }
        
        public static float4 GetClr(this ClrInstance instance, ref FastNoise noise, ref ThemeMatrix themeMatrix)
        {
            switch (instance.Type)
            {
                case ColorType.Value:
                {
                    return instance.Value;
                }
                case ColorType.ThemeRef:
                {
                    return themeMatrix[instance.Additional];
                }
                case ColorType.RandomMinMax:
                {
                    var rt = noise.GetWhiteNoise_XPlus(instance.Frame, instance.Value.x, instance.Value2.x) / 2f + 0.5f;
                    var gt = noise.GetWhiteNoise_YPlus(instance.Frame, instance.Value.y, instance.Value2.y) / 2f + 0.5f;
                    var bt = noise.GetWhiteNoise_XMinus(instance.Frame, instance.Value.z, instance.Value2.z) / 2f + 0.5f;
                    var at = noise.GetWhiteNoise_YMinus(instance.Frame, instance.Value.w, instance.Value2.w) / 2f + 0.5f;
                    return new float4(rt, gt, bt, at);
                }
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
        
        public static float2 GetShake(this ShakeInstance instance, ref FastNoise noise, int frame)
        {
            var xt = noise.GetWhiteNoise_XMinus(frame * instance.Speed);
            var yt = noise.GetWhiteNoise_YMinus(frame * instance.Speed);
            var result = instance.Intensity * new float2(xt, yt);
            // Debug.Log($"result: {result}, frame: {frame}");
            return result;
        }
        
        public static float GetZoom(this ZoomInstance instance, ref FastNoise noise)
        {
            switch (instance.Type)
            {
                case FloatType.Value:
                {
                    return instance.Value;
                }
                case FloatType.RandomMinMax:
                {
                    var zt = noise.GetWhiteNoise_ZPlus(instance.Frame, instance.Value, instance.Value2) / 2f + 0.5f;
                    var zRect = math.lerp(instance.Value, instance.Value2, zt);
                    return zRect;
                }
                case FloatType.RandomMinMaxStep:
                {
                    var zt = noise.GetWhiteNoise_ZPlus(instance.Frame, instance.Value, instance.Value2) / 2f + 0.5f;
                    var zRect = math.lerp(instance.Value, instance.Value2, zt);
                    zRect = UtilsMath.ClampStep(zRect, instance.Value, instance.Value2, instance.Additional); // step
                    return zRect;
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }

        public static float GetRealAspect() => Screen.width / (float)Screen.height;
        
        public static float GetGameAspect(this ScreenLimitInstance instance)
        {
            switch (instance.Type)
            {
                case ScreenLimitType.None:
                {
                    return GetRealAspect();
                }
                case ScreenLimitType.Fixed:
                {
                    return instance.Value;
                }
                case ScreenLimitType.Bounds:
                {
                    var aspect = GetRealAspect();
                    aspect = math.clamp(aspect, instance.Value, instance.Value2);
                    return aspect;
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }
    }
}