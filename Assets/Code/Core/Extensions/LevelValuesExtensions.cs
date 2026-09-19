using System;
using System.Collections.Generic;
using BH.SDK.Models.Enums.Values;
using BH.SDK.Models.Values;
using UnityEngine;

namespace BH.Core.Extensions
{
    public static class LevelValuesExtensions
    {
        public static FloatValue ToFloatValue(this float value) => new(value);
        public static IntValue ToIntValue(this int value) => new(value);
        public static Vector2Value ToVector2Value(this Vector2 value) => new(value.x, value.y);
        public static Vector3Value ToVector3Value(this Vector3 value) => new(value.x, value.y, value.z);
        public static Vector4Value ToVector4Value(this Vector4 value) => new(value.x, value.y, value.z, value.w);
        public static Color4Value ToColorValue(this Color value) => new(value.r, value.g, value.b, value.a);

        public static GradientValue ToGradientValue(this Gradient value)
        {
            var alphaKeys = new List<GradientAlphaKeyValue>(value.alphaKeyCount);
            var colorKeys = new List<GradientColorKeyValue>(value.colorKeyCount);
            
            foreach (var alphaKey in value.alphaKeys)
                alphaKeys.Add(alphaKey.ToGradientAlphaKeyValue());
            foreach (var colorKey in value.colorKeys)
                colorKeys.Add(colorKey.ToGradientColorKeyValue());

            var mode = (GradientInterpolationMode)value.mode;
            var colorSpace = (GradientColorSpace)value.colorSpace;
            return new GradientValue(colorKeys, alphaKeys, mode, colorSpace);
        }
        public static Gradient ToGradient(this GradientValue value)
        {
            Span<GradientColorKey> colorKeys = stackalloc GradientColorKey[value.ColorKeys.Count];
            Span<GradientAlphaKey> alphaKeys = stackalloc GradientAlphaKey[value.AlphaKeys.Count];
            
            for (var i = 0; i < colorKeys.Length; i++) colorKeys[i] = value.ColorKeys[i].ToGradientColorKey();
            for (var i = 0; i < alphaKeys.Length; i++) alphaKeys[i] = value.AlphaKeys[i].ToGradientAlphaKey();

            var gradient = new Gradient();
            gradient.SetKeys(colorKeys, alphaKeys);
            gradient.mode = (GradientMode)value.Mode;
            gradient.colorSpace = (ColorSpace)value.ColorSpace;
            
            return gradient;
        }
        
        public static CurveValue ToCurveValue(this AnimationCurve value)
        {
            var keyFrames = new List<CurveKeyframeValue>(value.length);
            foreach (var keyframe in value.keys)
                keyFrames.Add(keyframe.ToCurveKeyValue());
            var preWrapMode = (CurveWrapMode)value.preWrapMode;
            var postWrapMode = (CurveWrapMode)value.postWrapMode;
            return new CurveValue(keyFrames, preWrapMode, postWrapMode);
        }

        public static AnimationCurve ToCurve(this CurveValue value)
        {
            Span<Keyframe> keyframes = stackalloc Keyframe[value.KeyFrames.Count];
            for (var i = 0; i < value.KeyFrames.Count; i++) keyframes[i] = value.KeyFrames[i].ToCurveKey();
            
            var curve = new AnimationCurve();
            curve.SetKeys(keyframes);
            curve.preWrapMode = (WrapMode)value.PreWrapMode;
            curve.postWrapMode = (WrapMode)value.PostWrapMode;
            
            return curve;
        }
        
        public static Keyframe ToCurveKey(this CurveKeyframeValue value)
        {
            var keyframe = new Keyframe(value.Time, value.Value, 
                value.InTangent, value.OutTangent, value.InWeight, value.OutWeight)
            {
                weightedMode = (WeightedMode)value.WeightedMode,
#pragma warning disable CS0618 // Type or member is obsolete
                tangentMode = (int)value.TangentMode,
#pragma warning restore CS0618 // Type or member is obsolete
            };
            return keyframe;
        }
        public static GradientAlphaKey ToGradientAlphaKey(this GradientAlphaKeyValue value)
            => new(value.Alpha, value.Time);
        public static GradientColorKey ToGradientColorKey(this GradientColorKeyValue value)
            => new(value.Color4.ToColor(), value.Time);

        public static CurveKeyframeValue ToCurveKeyValue(this Keyframe value)
        {
            // BrokenTangents is RECOVERED here rather than read: Unity keeps brokenness in the
            // obsolete tangentMode bitfield, which this deliberately does not decode, and two
            // different tangents are what brokenness MEANS whatever bit says so. A preset whose
            // sides agree is smooth, and stays smooth when the curve editor mirrors a drag.
            return new CurveKeyframeValue(value.time, value.value,
                (CurveWeightedMode)value.weightedMode, CurveTangentMode.Free, 
                value.inTangent, value.outTangent, value.inWeight, value.outWeight,
                !Mathf.Approximately(value.inTangent, value.outTangent));
        }
        public static GradientAlphaKeyValue ToGradientAlphaKeyValue(this GradientAlphaKey value)
            => new(value.alpha, value.time);
        public static GradientColorKeyValue ToGradientColorKeyValue(this GradientColorKey value)
            => new(value.color.ToColorValue(), value.time);
    }
}