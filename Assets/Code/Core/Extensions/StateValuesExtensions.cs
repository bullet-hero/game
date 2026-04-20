using System;
using BH.Shared;
using BH.Shared.Extensions;
using BHSDK.Models;
using BHSDK.Models.Enum.Values;
using BHSDK.Models.Objects;
using BHSDK.Models.Values;
using Core.Models;
using Core.Models.Interfaces;
using Core.Models.Values;
using Core.Utils;
using Unity.Mathematics;
using UnityEngine;

namespace Core.Extensions
{
    public static class StateValuesExtensions
    {
        public static float GetFloat<T>(this T state, ref FastNoise noise, int frame)
            where T : unmanaged, IFloatState
        {
            switch (state.GetType())
            {
                case FloatType.Value:
                {
                    return state.GetValue();
                }
                case FloatType.RandomMinMax:
                {
                    var value = state.GetValue();
                    var value2 = state.GetValue2();
                    
                    var t = UtilsMath.Redistribute01(noise.GetWhiteNoise_XPlus(frame, value, value2));
                    var rect = math.lerp(value, value2, t);
                    return rect;
                }
                case FloatType.RandomMinMaxStep:
                {
                    var value = state.GetValue();
                    var value2 = state.GetValue2();
                    var step = state.GetAdditional();
                    
                    var t = UtilsMath.Redistribute01(noise.GetWhiteNoise_XPlus(frame, value, value2));
                    var rect = math.lerp(value, value2, t);
                    rect = UtilsMath.ClampStep(rect, value, value2, step);
                    return rect;
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }
        
        public static float2 GetFloat2<T>(this T state, ref FastNoise noise, int frame)
            where T : unmanaged, IVector2State
        {
            switch (state.GetType())
            {
                case VectorType.Value:
                {
                    return state.GetValue();
                }
                case VectorType.RandomRect:
                {
                    var value = state.GetValue();
                    var value2 = state.GetValue2();
                    
                    var xt = UtilsMath.Redistribute01(noise.GetWhiteNoise_XPlus(frame, value.x, value2.x));
                    var yt = UtilsMath.Redistribute01(noise.GetWhiteNoise_YPlus(frame, value.y, value2.y));
                    var xRect = math.lerp(value.x, value2.x, xt);
                    var yRect = math.lerp(value.y, value2.y, yt);
                    
                    return new float2(xRect, yRect);
                }
                case VectorType.RandomRectStep:
                {
                    var value = state.GetValue();
                    var value2 = state.GetValue2();
                    var step = state.GetAdditional();
                    
                    var xt = UtilsMath.Redistribute01(noise.GetWhiteNoise_XPlus(frame, value.x, value2.x));
                    var yt = UtilsMath.Redistribute01(noise.GetWhiteNoise_YPlus(frame, value.y, value2.y));
                    var xRect = math.lerp(value.x, value2.x, xt);
                    var yRect = math.lerp(value.y, value2.y, yt);
                    xRect = UtilsMath.ClampStep(xRect, value.x, value2.x, step);
                    yRect = UtilsMath.ClampStep(yRect, value.y, value2.y, step);
                    
                    return new float2(xRect, yRect);
                }
                case VectorType.RandomCircle:
                {
                    var value = state.GetValue();
                    var radius = state.GetAdditional();
                    
                    // https://www.youtube.com/watch?v=4y_nmpv-9lI
                    // Use distribution through Sqrt, because it uses one number. Not optimal, but random predicted
                    var distanceDistribution = noise.GetWhiteNoise_XMinus(frame, value.x, value.y);
                    var distance = math.sqrt(distanceDistribution) * radius;
                    
                    var angleRadians = noise.GetWhiteNoise_XPlus(frame, value.x, value.y) * math.PI; // -PI - PI
                    var circlePoint = UtilsMath.PointInCircle(value.x, value.y, angleRadians, distance);
                    
                    return new float2(circlePoint.x, circlePoint.y);
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }
        
        public static float3 GetFloat3<T>(this T state, ref FastNoise noise, int frame)
            where T : unmanaged, IVector3State
        {
            switch (state.GetType())
            {
                case VectorType.Value:
                {
                    return state.GetValue();
                }
                case VectorType.RandomRect:
                {
                    var value = state.GetValue();
                    var value2 = state.GetValue2();
                    
                    var xt = UtilsMath.Redistribute01(noise.GetWhiteNoise_XPlus(frame, value.x, value2.x));
                    var yt = UtilsMath.Redistribute01(noise.GetWhiteNoise_YPlus(frame, value.y, value2.y));
                    var zt = UtilsMath.Redistribute01(noise.GetWhiteNoise_ZPlus(frame, value.z, value2.z));
                    var xRect = math.lerp(value.x, value2.x, xt);
                    var yRect = math.lerp(value.y, value2.y, yt);
                    var zRect = math.lerp(value.z, value2.z, zt);
                    
                    return new float3(xRect, yRect, zRect);
                }
                case VectorType.RandomRectStep:
                {
                    var value = state.GetValue();
                    var value2 = state.GetValue2();
                    var step = state.GetAdditional();
                    
                    var xt = UtilsMath.Redistribute01(noise.GetWhiteNoise_XPlus(frame, value.x, value2.x));
                    var yt = UtilsMath.Redistribute01(noise.GetWhiteNoise_YPlus(frame, value.y, value2.y));
                    var zt = UtilsMath.Redistribute01(noise.GetWhiteNoise_ZPlus(frame, value.z, value2.z));
                    var xRect = math.lerp(value.x, value2.x, xt);
                    var yRect = math.lerp(value.y, value2.y, yt);
                    var zRect = math.lerp(value.z, value2.z, zt);
                    xRect = UtilsMath.ClampStep(xRect, value.x, value2.x, step);
                    yRect = UtilsMath.ClampStep(yRect, value.y, value2.y, step);
                    zRect = UtilsMath.ClampStep(zRect, value.z, value2.z, step);
                    
                    return new float3(xRect, yRect, zRect);
                }
                case VectorType.RandomCircle:
                {
                    const float sqrt3 = 1f / 3f;
                    var value = state.GetValue();
                    var radius = state.GetAdditional();
                    
                    var distanceDistribution = UtilsMath.Redistribute01(noise.GetWhiteNoise_XMinus(frame, value.y, value.z));
                    var distance = math.pow(distanceDistribution, sqrt3) * radius;
                    
                    var pointX = noise.GetWhiteNoise_XPlus(frame, value.x);
                    var pointY = noise.GetWhiteNoise_YPlus(frame, value.y);
                    var pointZ = noise.GetWhiteNoise_ZPlus(frame, value.z);
                    var point = math.normalize(new float3(pointX, pointY, pointZ));
                    
                    return point * distance;
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }
        
        public static float4 GetFloat4<T>(this T state, ref FastNoise noise, int frame)
            where T : unmanaged, IVector4State
        {
            switch (state.GetType())
            {
                case VectorType.Value:
                {
                    return state.GetValue();
                }
                case VectorType.RandomRect:
                {
                    var value = state.GetValue();
                    var value2 = state.GetValue2();
                    
                    var xt = UtilsMath.Redistribute01(noise.GetWhiteNoise_XPlus(frame, value.x, value2.x));
                    var yt = UtilsMath.Redistribute01(noise.GetWhiteNoise_YPlus(frame, value.y, value2.y));
                    var zt = UtilsMath.Redistribute01(noise.GetWhiteNoise_ZPlus(frame, value.z, value2.z));
                    var wt = UtilsMath.Redistribute01(noise.GetWhiteNoise_ZMinus(frame, value.w, value2.w));
                    var xRect = math.lerp(value.x, value2.x, xt);
                    var yRect = math.lerp(value.y, value2.y, yt);
                    var zRect = math.lerp(value.z, value2.z, zt);
                    var wRect = math.lerp(value.w, value2.w, wt);
                    
                    return new float4(xRect, yRect, zRect, wRect);
                }
                case VectorType.RandomRectStep:
                {
                    var value = state.GetValue();
                    var value2 = state.GetValue2();
                    var step = state.GetAdditional();
                    
                    var xt = UtilsMath.Redistribute01(noise.GetWhiteNoise_XPlus(frame, value.x, value2.x));
                    var yt = UtilsMath.Redistribute01(noise.GetWhiteNoise_YPlus(frame, value.y, value2.y));
                    var zt = UtilsMath.Redistribute01(noise.GetWhiteNoise_ZPlus(frame, value.z, value2.z));
                    var wt = UtilsMath.Redistribute01(noise.GetWhiteNoise_ZMinus(frame, value.w, value2.w));
                    var xRect = math.lerp(value.x, value2.x, xt);
                    var yRect = math.lerp(value.y, value2.y, yt);
                    var zRect = math.lerp(value.z, value2.z, zt);
                    var wRect = math.lerp(value.w, value2.w, wt);
                    xRect = UtilsMath.ClampStep(xRect, value.x, value2.x, step);
                    yRect = UtilsMath.ClampStep(yRect, value.y, value2.y, step);
                    zRect = UtilsMath.ClampStep(zRect, value.z, value2.z, step);
                    wRect = UtilsMath.ClampStep(wRect, value.w, value2.w, step);
                    
                    return new float4(xRect, yRect, zRect, wRect);
                }
                case VectorType.RandomCircle:
                {
                    const float sqrt4 = 1f / 4f;
                    var value = state.GetValue();
                    var radius = state.GetAdditional();
                    
                    var distanceDistribution = UtilsMath.Redistribute01(noise.GetWhiteNoise_XMinus(frame, value.z, value.w));
                    var distance = math.pow(distanceDistribution, sqrt4) * radius;
                    
                    var pointX = noise.GetWhiteNoise_XPlus(frame, value.x);
                    var pointY = noise.GetWhiteNoise_YPlus(frame, value.y);
                    var pointZ = noise.GetWhiteNoise_ZPlus(frame, value.z);
                    var pointW = noise.GetWhiteNoise_ZMinus(frame, value.w);
                    var point = math.normalize(new float4(pointX, pointY, pointZ, pointW));
                    
                    return point * distance;
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }
        
        public static float4 GetColor<T>(this T state, ref FastNoise noise, ref ThemeMatrix themeMatrix, int frame)
            where T : unmanaged, IColor4State
        {
            switch (state.GetType())
            {
                case ColorType.Value:
                {
                    return state.GetValue();
                }
                case ColorType.ThemeRef:
                {
                    var themeIndex = state.GetAdditional();
                    return themeMatrix[themeIndex];
                }
                case ColorType.RandomMinMax:
                {
                    var value = state.GetValue();
                    var value2 = state.GetValue2();
                    
                    var rt = UtilsMath.Redistribute01(noise.GetWhiteNoise_XPlus(frame, value.x, value2.x));
                    var gt = UtilsMath.Redistribute01(noise.GetWhiteNoise_YPlus(frame, value.y, value2.y));
                    var bt = UtilsMath.Redistribute01(noise.GetWhiteNoise_XMinus(frame, value.z, value2.z));
                    var at = UtilsMath.Redistribute01(noise.GetWhiteNoise_YMinus(frame, value.w, value2.w));
                    return new float4(rt, gt, bt, at);
                }
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
        
        public static bool IsActive<T>(this T state)
            where T : unmanaged, IAudioState
        {
            return AudioStatic.IsActiveMixLevel(state.GetMixLevel());
        }

        public static Keyframe GetKey(this CurveKeyState state)
        {
            var keyframe = new Keyframe(state.Time, state.Value,
                state.InTangent, state.OutTangent, state.InWeight, state.OutWeight)
            {
                weightedMode = (WeightedMode)state.WeightedMode,
                
#pragma warning disable CS0618 // Type or member is obsolete
                tangentMode = (int)state.TangentMode,
#pragma warning restore CS0618 // Type or member is obsolete
            };
            return keyframe;
        }
        public static GradientColorKey GetColorKey(this GradientColorKeyState state)
        {
            return new GradientColorKey(state.ColorHDR.ToColor(), state.Time);
        }
        public static GradientAlphaKey GetAlphaKey(this GradientAlphaKeyState state)
        {
            return new GradientAlphaKey(state.Alpha, state.Time);
        }

        public static void Initialize(this AnimationCurve curve, ref CurveState curveState)
        {
            var counter = 0;
            Span<Keyframe> keys = stackalloc Keyframe[CurveState.Length];
            for (var i = 0; i < CurveState.Length; i++)
            {
                ref var keyState = ref curveState.GetRef(i);
                if (keyState.Active) keys[counter++] = keyState.GetKey();
            }
            ReadOnlySpan<Keyframe> result = keys.Slice(0, counter);
            
            curve.postWrapMode = (WrapMode)curveState.PreWrapMode;
            curve.preWrapMode = (WrapMode)curveState.PreWrapMode;
            curve.SetKeys(result);
        }
        public static void Initialize(this Gradient gradient, ref GradientState gradientState)
        {
            int counterColor = 0, counterAlpha = 0;
            Span<GradientColorKey> colorKeys = stackalloc GradientColorKey[GradientState.ColorLength];
            Span<GradientAlphaKey> alphaKeys = stackalloc GradientAlphaKey[GradientState.AlphaLength];
            
            for (var i = 0; i < GradientValue.MaxCount; i++)
            {
                ref var colorKeyState = ref gradientState.GetRefColor(i);
                ref var alphaKeyState = ref gradientState.GetRefAlpha(i);
                
                if (colorKeyState.Active) colorKeys[counterColor++] = colorKeyState.GetColorKey();
                if (alphaKeyState.Active) alphaKeys[counterAlpha++] = alphaKeyState.GetAlphaKey();
            }
            
            ReadOnlySpan<GradientColorKey> colorResult = colorKeys.Slice(0, counterColor);
            ReadOnlySpan<GradientAlphaKey> alphaResult = alphaKeys.Slice(0, counterAlpha);

            gradient.mode = (GradientMode)gradientState.Mode;
            gradient.colorSpace = (ColorSpace)gradientState.ColorSpace;
            gradient.SetKeys(colorResult, alphaResult);
        }

        public static AnimationCurve CreateDefaultCurve()
        {
            var curve = new AnimationCurve();
            
            // Trick to allocate necessary array under class
            ReadOnlySpan<Keyframe> dummyKeys = stackalloc Keyframe[GradientState.ColorLength];
            curve.SetKeys(dummyKeys);
            return curve;
        }
        public static Gradient CreateDefaultGradient()
        {
            var gradient = new Gradient();
            
            // Trick to allocate necessary array under class
            ReadOnlySpan<GradientColorKey> dummyColorKeys = stackalloc GradientColorKey[GradientState.ColorLength];
            ReadOnlySpan<GradientAlphaKey> dummyAlphaKeys = stackalloc GradientAlphaKey[GradientState.AlphaLength];
            gradient.SetKeys(dummyColorKeys, dummyAlphaKeys);
            
            return gradient;
        }
    }
}