using System;
using BH.Core.Models;
using BH.Core.Models.Interfaces;
using BH.Core.Models.KeyStates;
using BH.Core.Models.States;
using BH.Core.Utils;
using BH.SDK.Models.Enum.Values;
using BH.SDK.Rules;
using BH.Shared;
using BH.Shared.Extensions;
using BH.Shared.Utils;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Core.Extensions
{
    public static class StateValuesExtensions
    {
        public static int GetInt<T>(this T state, ref FastNoise noise, int frame)
            where T : unmanaged, IIntState
        {
            switch (state.GetType())
            {
                case IntType.Value:
                {
                    return state.GetValue();
                }
                case IntType.RandomMinMax:
                {
                    var value = state.GetValue();
                    var value2 = state.GetValue2();
                    
                    var t = UtilsMath.Redistribute_m11_01(noise.GetWhiteNoise_XPlus(frame, value, value2));
                    var rect = math.lerp(value, value2, t);
                    return (int)rect;
                }
                case IntType.RandomMinMaxStep:
                {
                    var value = state.GetValue();
                    var value2 = state.GetValue2();
                    var step = state.GetAdditional();
                    
                    var t = UtilsMath.Redistribute_m11_01(noise.GetWhiteNoise_XPlus(frame, value, value2));
                    var rect = math.lerp(value, value2, t);
                    rect = UtilsMath.ClampStep(rect, value, value2, step);
                    return (int)rect;
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }
        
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
                    
                    var t = UtilsMath.Redistribute_m11_01(noise.GetWhiteNoise_XPlus(frame, value, value2));
                    var rect = math.lerp(value, value2, t);
                    return rect;
                }
                case FloatType.RandomMinMaxStep:
                {
                    var value = state.GetValue();
                    var value2 = state.GetValue2();
                    var step = state.GetAdditional();
                    
                    var t = UtilsMath.Redistribute_m11_01(noise.GetWhiteNoise_XPlus(frame, value, value2));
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
                    
                    var xt = UtilsMath.Redistribute_m11_01(noise.GetWhiteNoise_XPlus(frame, value.x, value2.x));
                    var yt = UtilsMath.Redistribute_m11_01(noise.GetWhiteNoise_YPlus(frame, value.y, value2.y));
                    var xRect = math.lerp(value.x, value2.x, xt);
                    var yRect = math.lerp(value.y, value2.y, yt);
                    
                    return new float2(xRect, yRect);
                }
                case VectorType.RandomRectStep:
                {
                    var value = state.GetValue();
                    var value2 = state.GetValue2();
                    var step = state.GetAdditional();
                    
                    var xt = UtilsMath.Redistribute_m11_01(noise.GetWhiteNoise_XPlus(frame, value.x, value2.x));
                    var yt = UtilsMath.Redistribute_m11_01(noise.GetWhiteNoise_YPlus(frame, value.y, value2.y));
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
                    var distanceDistribution = UtilsMath.Redistribute_m11_01(noise.GetWhiteNoise_XMinus(frame, value.x, value.y));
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
                    
                    var xt = UtilsMath.Redistribute_m11_01(noise.GetWhiteNoise_XPlus(frame, value.x, value2.x));
                    var yt = UtilsMath.Redistribute_m11_01(noise.GetWhiteNoise_YPlus(frame, value.y, value2.y));
                    var zt = UtilsMath.Redistribute_m11_01(noise.GetWhiteNoise_ZPlus(frame, value.z, value2.z));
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
                    
                    var xt = UtilsMath.Redistribute_m11_01(noise.GetWhiteNoise_XPlus(frame, value.x, value2.x));
                    var yt = UtilsMath.Redistribute_m11_01(noise.GetWhiteNoise_YPlus(frame, value.y, value2.y));
                    var zt = UtilsMath.Redistribute_m11_01(noise.GetWhiteNoise_ZPlus(frame, value.z, value2.z));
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
                    
                    var distanceDistribution = UtilsMath.Redistribute_m11_01(noise.GetWhiteNoise_XMinus(frame, value.y, value.z));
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
                    
                    var xt = UtilsMath.Redistribute_m11_01(noise.GetWhiteNoise_XPlus(frame, value.x, value2.x));
                    var yt = UtilsMath.Redistribute_m11_01(noise.GetWhiteNoise_YPlus(frame, value.y, value2.y));
                    var zt = UtilsMath.Redistribute_m11_01(noise.GetWhiteNoise_ZPlus(frame, value.z, value2.z));
                    var wt = UtilsMath.Redistribute_m11_01(noise.GetWhiteNoise_ZMinus(frame, value.w, value2.w));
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
                    
                    var xt = UtilsMath.Redistribute_m11_01(noise.GetWhiteNoise_XPlus(frame, value.x, value2.x));
                    var yt = UtilsMath.Redistribute_m11_01(noise.GetWhiteNoise_YPlus(frame, value.y, value2.y));
                    var zt = UtilsMath.Redistribute_m11_01(noise.GetWhiteNoise_ZPlus(frame, value.z, value2.z));
                    var wt = UtilsMath.Redistribute_m11_01(noise.GetWhiteNoise_ZMinus(frame, value.w, value2.w));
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
                    
                    var distanceDistribution = UtilsMath.Redistribute_m11_01(noise.GetWhiteNoise_XMinus(frame, value.z, value.w));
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
        
        public static float4 GetColor4<T>(this T state, ref FastNoise noise, ref ThemeMatrix themeMatrix, int frame)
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
                    
                    var rt = UtilsMath.Redistribute_m11_01(noise.GetWhiteNoise_XPlus(frame, value.x, value2.x));
                    var gt = UtilsMath.Redistribute_m11_01(noise.GetWhiteNoise_YPlus(frame, value.y, value2.y));
                    var bt = UtilsMath.Redistribute_m11_01(noise.GetWhiteNoise_XMinus(frame, value.z, value2.z));
                    var at = UtilsMath.Redistribute_m11_01(noise.GetWhiteNoise_YMinus(frame, value.w, value2.w));
                    var r = math.lerp(value.x, value2.x, rt);
                    var g = math.lerp(value.y, value2.y, gt);
                    var b = math.lerp(value.z, value2.z, bt);
                    var a = math.lerp(value.w, value2.w, at);
                    return new float4(r, g, b, a);
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }
        
        public static (float4, float4) GetColor8<T>(this T state, ref FastNoise noise, ref ThemeMatrix themeMatrix, int frame)
            where T : unmanaged, IColor8State
        {
            float4 colorA;
            switch (state.GetTypeA())
            {
                case ColorType.Value:
                {
                    colorA = state.GetValueA1();
                    break;
                }
                case ColorType.ThemeRef:
                {
                    var themeIndex = state.GetAdditionalA();
                    colorA = themeMatrix[themeIndex];
                    break;
                }
                case ColorType.RandomMinMax:
                {
                    var value = state.GetValueA1();
                    var value2 = state.GetValueA2();
                    
                    var rt = UtilsMath.Redistribute_m11_01(noise.GetWhiteNoise_XPlus(frame, value.x, value2.x));
                    var gt = UtilsMath.Redistribute_m11_01(noise.GetWhiteNoise_YPlus(frame, value.y, value2.y));
                    var bt = UtilsMath.Redistribute_m11_01(noise.GetWhiteNoise_XMinus(frame, value.z, value2.z));
                    var at = UtilsMath.Redistribute_m11_01(noise.GetWhiteNoise_YMinus(frame, value.w, value2.w));
                    var r = math.lerp(value.x, value2.x, rt);
                    var g = math.lerp(value.y, value2.y, gt);
                    var b = math.lerp(value.z, value2.z, bt);
                    var a = math.lerp(value.w, value2.w, at);
                    colorA = new float4(r, g, b, a);
                    break;
                }
                default: throw new ArgumentOutOfRangeException();
            }
            
            float4 colorB;
            switch (state.GetTypeB())
            {
                case ColorType.Value:
                {
                    colorB = state.GetValueB1();
                    break;
                }
                case ColorType.ThemeRef:
                {
                    var themeIndex = state.GetAdditionalB();
                    colorB = themeMatrix[themeIndex];
                    break;
                }
                case ColorType.RandomMinMax:
                {
                    var value = state.GetValueB1();
                    var value2 = state.GetValueB2();
                    
                    var rt = UtilsMath.Redistribute_m11_01(noise.GetWhiteNoise_XPlus(frame, value.x, value2.x));
                    var gt = UtilsMath.Redistribute_m11_01(noise.GetWhiteNoise_YPlus(frame, value.y, value2.y));
                    var bt = UtilsMath.Redistribute_m11_01(noise.GetWhiteNoise_XMinus(frame, value.z, value2.z));
                    var at = UtilsMath.Redistribute_m11_01(noise.GetWhiteNoise_YMinus(frame, value.w, value2.w));
                    var r = math.lerp(value.x, value2.x, rt);
                    var g = math.lerp(value.y, value2.y, gt);
                    var b = math.lerp(value.z, value2.z, bt);
                    var a = math.lerp(value.w, value2.w, at);
                    colorB = new float4(r, g, b, a);
                    break;
                }
                default: throw new ArgumentOutOfRangeException();
            }

            return (colorA, colorB);
        }
        
        public static float2 GetShake(this ShakeState state, ref FastNoise noise, int frame)
        {
            var xt = noise.GetWhiteNoise_XMinus(frame * state.Speed);
            var yt = noise.GetWhiteNoise_YMinus(frame * state.Speed);
            var result = state.Intensity * new float2(xt, yt);
            // Debug.Log($"result: {result}, frame: {frame}");
            return result;
        }
        
        public static bool IsActive<T>(this T state)
            where T : unmanaged, IAudioState
        {
            return AudioRules.IsActiveMixLevel(state.GetMixLevel());
        }

        public static Keyframe GetKey(this CurveKeyState state)
        {
            var keyframe = new Keyframe(state.time, state.value,
                state.inTangent, state.outTangent, state.inWeight, state.outWeight)
            {
                weightedMode = (WeightedMode)state.weightedMode,
                
#pragma warning disable CS0618 // Type or member is obsolete
                tangentMode = (int)state.tangentMode,
#pragma warning restore CS0618 // Type or member is obsolete
            };
            return keyframe;
        }
        public static GradientColorKey GetColorKey(this GradientColorKeyState state)
        {
            return new GradientColorKey(state.colorHDR.ToColor(), state.time);
        }
        public static GradientAlphaKey GetAlphaKey(this GradientAlphaKeyState state)
        {
            return new GradientAlphaKey(state.alpha, state.time);
        }

        public static void Initialize(this AnimationCurve curve, ref CurveState curveState)
        {
            Span<Keyframe> keys = stackalloc Keyframe[curveState.Length];
            
            for (var i = 0; i < curveState.Length; i++)
            {
                ref var keyState = ref curveState.GetRef(i);
                keys[i] = keyState.GetKey();
            }
            
            ReadOnlySpan<Keyframe> result = keys.Slice(0, curveState.Length);
            
            curve.postWrapMode = (WrapMode)curveState.PreWrapMode;
            curve.preWrapMode = (WrapMode)curveState.PreWrapMode;
            curve.SetKeys(result);
        }
        public static void Initialize(this Gradient gradient, ref GradientState gradientState)
        {
            Span<GradientAlphaKey> alphaKeys = stackalloc GradientAlphaKey[gradientState.AlphaLength];
            Span<GradientColorKey> colorKeys = stackalloc GradientColorKey[gradientState.ColorLength];

            for (var i = 0; i < gradientState.AlphaLength; i++)
            {
                ref var alphaKeyState = ref gradientState.GetRefAlpha(i);
                alphaKeys[i] = alphaKeyState.GetAlphaKey();
            }
            for (var i = 0; i < gradientState.ColorLength; i++)
            {
                ref var colorKeyState = ref gradientState.GetRefColor(i);
                colorKeys[i] = colorKeyState.GetColorKey();
            }
            
            ReadOnlySpan<GradientAlphaKey> alphaResult = alphaKeys.Slice(0, gradientState.AlphaLength);
            ReadOnlySpan<GradientColorKey> colorResult = colorKeys.Slice(0, gradientState.ColorLength);

            gradient.mode = (GradientMode)gradientState.Mode;
            gradient.colorSpace = (ColorSpace)gradientState.ColorSpace;
            gradient.SetKeys(colorResult, alphaResult);
        }

        public static AnimationCurve CreateDefaultCurve()
        {
            var curve = new AnimationCurve();
            
            // Trick to allocate necessary array under class
            ReadOnlySpan<Keyframe> dummyKeys = stackalloc Keyframe[CurveState.MaxLength];
            curve.SetKeys(dummyKeys);
            return curve;
        }
        public static Gradient CreateDefaultGradient()
        {
            var gradient = new Gradient();
            
            // Trick to allocate necessary array under class
            ReadOnlySpan<GradientAlphaKey> dummyAlphaKeys = stackalloc GradientAlphaKey[GradientState.MaxAlphaLength];
            ReadOnlySpan<GradientColorKey> dummyColorKeys = stackalloc GradientColorKey[GradientState.MaxColorLength];
            gradient.SetKeys(dummyColorKeys, dummyAlphaKeys);
            
            return gradient;
        }
    }
}