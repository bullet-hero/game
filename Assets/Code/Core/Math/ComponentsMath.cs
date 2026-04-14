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
        public static float2 GetPos(this PosState state, ref FastNoise noise, AlignmentState pivot, float2 sca)
        {
            var pivotOffset = pivot.GetAlignment(ref noise, state.Frame) * sca;
            switch (state.Value.Type)
            {
                case VectorType.Value:
                {
                    return pivotOffset + state.Value.Value;
                }
                case VectorType.RandomRect:
                {
                    var xt = noise.GetWhiteNoise_XPlus(state.Frame, state.Value.Value.x, state.Value.Value2.x) / 2f + 0.5f;
                    var yt = noise.GetWhiteNoise_YPlus(state.Frame, state.Value.Value.y, state.Value.Value2.y) / 2f + 0.5f;
                    var xRect = math.lerp(state.Value.Value.x, state.Value.Value2.x, xt);
                    var yRect = math.lerp(state.Value.Value.y, state.Value.Value2.y, yt);
                    return pivotOffset + new float2(xRect, yRect);
                }
                case VectorType.RandomRectStep:
                {
                    var xt = noise.GetWhiteNoise_XPlus(state.Frame, state.Value.Value.x, state.Value.Value2.x) / 2f + 0.5f;
                    var yt = noise.GetWhiteNoise_YPlus(state.Frame, state.Value.Value.y, state.Value.Value2.y) / 2f + 0.5f;
                    var xRect = math.lerp(state.Value.Value.x, state.Value.Value2.x, xt);
                    var yRect = math.lerp(state.Value.Value.y, state.Value.Value2.y, yt);
                    xRect = UtilsMath.ClampStep(xRect, state.Value.Value.x, state.Value.Value2.x, state.Value.Additional); // step
                    yRect = UtilsMath.ClampStep(yRect, state.Value.Value.y, state.Value.Value2.y, state.Value.Additional); // step
                    return pivotOffset + new float2(xRect, yRect);
                }
                case VectorType.RandomCircle:
                {
                    // https://www.youtube.com/watch?v=4y_nmpv-9lI
                    // Use distribution through Sqrt, because it uses one number.
                    // Not optimal, but random predicted
                    var distance = math.sqrt(noise.GetWhiteNoise_XPlus(state.Frame, state.Value.Value.x, state.Value.Value.y)) * state.Value.Additional; // radius
                    var angleRadians = noise.GetWhiteNoise_YPlus(state.Frame, state.Value.Value.x, state.Value.Value.y) * math.PI; // -PI - PI
                    
                    var circlePoint = UtilsMath.PointInCircle(state.Value.Value.x, state.Value.Value.y, angleRadians, distance);
                    return pivotOffset + circlePoint;
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }
        
        public static float2 GetPos(this PosState state, ref FastNoise noise)
        {
            switch (state.Value.Type)
            {
                case VectorType.Value:
                {
                    return state.Value.Value;
                }
                case VectorType.RandomRect:
                {
                    var xt = noise.GetWhiteNoise_XPlus(state.Frame, state.Value.Value.x, state.Value.Value2.x) / 2f + 0.5f;
                    var yt = noise.GetWhiteNoise_YPlus(state.Frame, state.Value.Value.y, state.Value.Value2.y) / 2f + 0.5f;
                    var xRect = math.lerp(state.Value.Value.x, state.Value.Value2.x, xt);
                    var yRect = math.lerp(state.Value.Value.y, state.Value.Value2.y, yt);
                    return new float2(xRect, yRect);
                }
                case VectorType.RandomRectStep:
                {
                    var xt = noise.GetWhiteNoise_XPlus(state.Frame, state.Value.Value.x, state.Value.Value2.x) / 2f + 0.5f;
                    var yt = noise.GetWhiteNoise_YPlus(state.Frame, state.Value.Value.y, state.Value.Value2.y) / 2f + 0.5f;
                    var xRect = math.lerp(state.Value.Value.x, state.Value.Value2.x, xt);
                    var yRect = math.lerp(state.Value.Value.y, state.Value.Value2.y, yt);
                    xRect = UtilsMath.ClampStep(xRect, state.Value.Value.x, state.Value.Value2.x, state.Value.Additional); // step
                    yRect = UtilsMath.ClampStep(yRect, state.Value.Value.y, state.Value.Value2.y, state.Value.Additional); // step
                    return new float2(xRect, yRect);
                }
                case VectorType.RandomCircle:
                {
                    // https://www.youtube.com/watch?v=4y_nmpv-9lI
                    // Use distribution through Sqrt, because it uses one number.
                    // Not optimal, but random predicted
                    var distance = math.sqrt(noise.GetWhiteNoise_XPlus(state.Frame, state.Value.Value.x, state.Value.Value.y)) * state.Value.Additional; // radius
                    var angleRadians = noise.GetWhiteNoise_YPlus(state.Frame, state.Value.Value.x, state.Value.Value.y) * math.PI; // -PI - PI
                    
                    var circlePoint = UtilsMath.PointInCircle(state.Value.Value.x, state.Value.Value.y, angleRadians, distance);
                    return circlePoint;
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }
        
        public static float2 GetAlignment(this AlignmentState state, ref FastNoise noise, int frame)
        {
            switch (state.Type)
            {
                case VectorType.Value:
                {
                    return state.Value;
                }
                case VectorType.RandomRect:
                {
                    var xt = noise.GetWhiteNoise_XPlus(frame, state.Value.x, state.Value2.x) / 2f + 0.5f;
                    var yt = noise.GetWhiteNoise_YPlus(frame, state.Value.y, state.Value2.y) / 2f + 0.5f;
                    var xRect = math.lerp(state.Value.x, state.Value2.x, xt);
                    var yRect = math.lerp(state.Value.y, state.Value2.y, yt);
                    return new float2(xRect, yRect);
                }
                case VectorType.RandomRectStep:
                {
                    var xt = noise.GetWhiteNoise_XPlus(frame, state.Value.x, state.Value2.x) / 2f + 0.5f;
                    var yt = noise.GetWhiteNoise_YPlus(frame, state.Value.y, state.Value2.y) / 2f + 0.5f;
                    var xRect = math.lerp(state.Value.x, state.Value2.x, xt);
                    var yRect = math.lerp(state.Value.y, state.Value2.y, yt);
                    xRect = UtilsMath.ClampStep(xRect, state.Value.x, state.Value2.x, state.Additional); // step
                    yRect = UtilsMath.ClampStep(yRect, state.Value.y, state.Value2.y, state.Additional); // step
                    return new float2(xRect, yRect);
                }
                case VectorType.RandomCircle:
                {
                    // https://www.youtube.com/watch?v=4y_nmpv-9lI
                    // Use distribution through Sqrt, because it uses one number.
                    // Not optimal, but random predicted
                    var distance = math.sqrt(noise.GetWhiteNoise_XPlus(frame, state.Value.x, state.Value.y)) * state.Additional; // radius
                    var angleRadians = noise.GetWhiteNoise_YPlus(frame, state.Value.x, state.Value.y) * math.PI; // -PI - PI
                    
                    var circlePoint = UtilsMath.PointInCircle(state.Value.x, state.Value.y, angleRadians, distance);
                    return circlePoint;
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }
        
        public static float GetRot(this RotState state, ref FastNoise noise)
        {
            switch (state.Value.Type)
            {
                case FloatType.Value:
                {
                    return state.Value.Value;
                }
                case FloatType.RandomMinMax:
                {
                    var zt = noise.GetWhiteNoise_ZPlus(state.Frame, state.Value.Value, state.Value.Value2) / 2f + 0.5f;
                    var zRect = math.lerp(state.Value.Value, state.Value.Value2, zt);
                    return zRect;
                }
                case FloatType.RandomMinMaxStep:
                {
                    var zt = noise.GetWhiteNoise_ZPlus(state.Frame, state.Value.Value, state.Value.Value2) / 2f + 0.5f;
                    var zRect = math.lerp(state.Value.Value, state.Value.Value2, zt);
                    zRect = UtilsMath.ClampStep(zRect, state.Value.Value, state.Value.Value2, state.Value.Additional); // step
                    return zRect;
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }
        
        public static float2 GetSca(this ScaState state, ref FastNoise noise)
        {
            switch (state.Type)
            {
                case VectorType.Value:
                {
                    return state.Value;
                }
                case VectorType.RandomRect:
                {
                    var xt = noise.GetWhiteNoise_XMinus(state.Frame, state.Value.x, state.Value2.x) / 2f + 0.5f;
                    var yt = noise.GetWhiteNoise_YMinus(state.Frame, state.Value.y, state.Value2.y) / 2f + 0.5f;
                    var xRect = math.lerp(state.Value.x, state.Value2.x, xt);
                    var yRect = math.lerp(state.Value.y, state.Value2.y, yt);
                    return new float2(xRect, yRect);
                }
                case VectorType.RandomRectStep:
                {
                    var xt = noise.GetWhiteNoise_XMinus(state.Frame, state.Value.x, state.Value2.x) / 2f + 0.5f;
                    var yt = noise.GetWhiteNoise_YMinus(state.Frame, state.Value.y, state.Value2.y) / 2f + 0.5f;
                    var xRect = math.lerp(state.Value.x, state.Value2.x, xt);
                    var yRect = math.lerp(state.Value.y, state.Value2.y, yt);
                    xRect = UtilsMath.ClampStep(xRect, state.Value.x, state.Value2.x, state.Additional); // step
                    yRect = UtilsMath.ClampStep(yRect, state.Value.y, state.Value2.y, state.Additional); // step
                    return new float2(xRect, yRect);
                }
                case VectorType.RandomCircle:
                {
                    // https://www.youtube.com/watch?v=4y_nmpv-9lI
                    // Use distribution through Sqrt, because it uses one number.
                    // Not optimal, but random predicted
                    var distance = math.sqrt(noise.GetWhiteNoise_XMinus(state.Frame, state.Value.x, state.Value.y)) * state.Additional; // radius
                    var angleRadians = noise.GetWhiteNoise_ZMinus(state.Frame, state.Value.x, state.Value.y) * math.PI; // -PI - PI
                    
                    var circlePoint = UtilsMath.PointInCircle(state.Value.x, state.Value.y, angleRadians, distance);
                    return circlePoint;
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }
        
        public static float4 GetClr(this ClrState state, ref FastNoise noise, ref ThemeMatrix themeMatrix)
        {
            switch (state.Type)
            {
                case ColorType.Value:
                {
                    return state.Value;
                }
                case ColorType.ThemeRef:
                {
                    return themeMatrix[state.Additional];
                }
                case ColorType.RandomMinMax:
                {
                    var rt = noise.GetWhiteNoise_XPlus(state.Frame, state.Value.x, state.Value2.x) / 2f + 0.5f;
                    var gt = noise.GetWhiteNoise_YPlus(state.Frame, state.Value.y, state.Value2.y) / 2f + 0.5f;
                    var bt = noise.GetWhiteNoise_XMinus(state.Frame, state.Value.z, state.Value2.z) / 2f + 0.5f;
                    var at = noise.GetWhiteNoise_YMinus(state.Frame, state.Value.w, state.Value2.w) / 2f + 0.5f;
                    return new float4(rt, gt, bt, at);
                }
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
        
        public static float2 GetShake(this ShakeState state, ref FastNoise noise, int frame)
        {
            var xt = noise.GetWhiteNoise_XMinus(frame * state.Speed);
            var yt = noise.GetWhiteNoise_YMinus(frame * state.Speed);
            var result = state.Intensity * new float2(xt, yt);
            // Debug.Log($"result: {result}, frame: {frame}");
            return result;
        }
        
        public static float GetZoom(this ZoomState state, ref FastNoise noise)
        {
            switch (state.Value.Type)
            {
                case FloatType.Value:
                {
                    return state.Value.Value;
                }
                case FloatType.RandomMinMax:
                {
                    var zt = noise.GetWhiteNoise_ZPlus(state.Frame, state.Value.Value, state.Value.Value2) / 2f + 0.5f;
                    var zRect = math.lerp(state.Value.Value, state.Value.Value2, zt);
                    return zRect;
                }
                case FloatType.RandomMinMaxStep:
                {
                    var zt = noise.GetWhiteNoise_ZPlus(state.Frame, state.Value.Value, state.Value.Value2) / 2f + 0.5f;
                    var zRect = math.lerp(state.Value.Value, state.Value.Value2, zt);
                    zRect = UtilsMath.ClampStep(zRect, state.Value.Value, state.Value.Value2, state.Value.Additional); // step
                    return zRect;
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }

        public static float GetRealAspect() => Screen.width / (float)Screen.height;
        
        public static float GetGameAspect(this ScreenLimitState state)
        {
            switch (state.Type)
            {
                case ScreenLimitType.None:
                {
                    return GetRealAspect();
                }
                case ScreenLimitType.Fixed:
                {
                    return state.Value;
                }
                case ScreenLimitType.Bounds:
                {
                    var aspect = GetRealAspect();
                    aspect = math.clamp(aspect, state.Value, state.Value2);
                    return aspect;
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }
    }
}