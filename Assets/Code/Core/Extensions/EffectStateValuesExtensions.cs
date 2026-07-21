using System;
using System.Collections.Generic;
using BH.Core.Models.States;
using BH.SDK.Models.Effects;
using BH.SDK.Models.Enum.Effects;
using BH.SDK.Models.Enum.Values;
using BH.SDK.Models.Interfaces.Effects;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Values;

namespace BH.Core.Extensions
{
    /// <summary>
    /// State -> Value reverse converters for the 5 polymorphic effect sub-models
    /// (IEffectShape/IEffectShapeSpread/IEffectAngle/IEffectScale/IEffectColor), needed to round-trip
    /// EffectXxxState (LevelState, flattened generic-slot struct - see EffectXxxState's own doc/
    /// constructor) back into an editable SDK object for the in-game level editor's effect
    /// inspector. Each method mirrors, in reverse, the switch statement inside the matching
    /// EffectXxxState(IEffectXxx) constructor - keep the two in lockstep if a variant's field
    /// mapping ever changes. Also includes Color4State/CurveState/GradientState reverse converters
    /// (same reasoning as LevelStateValuesExtensions.ToIFloat/ToIVector2/ToIVector3, just for the
    /// effect-specific tagged types that live here instead).
    /// </summary>
    public static class EffectStateValuesExtensions
    {
        public static IEffectShape ToIEffectShape(this EffectShapeState state)
        {
            switch (state.type)
            {
                case EffectShapeType.Point:
                    return new EffectShapePoint();
                case EffectShapeType.Circle:
                    return new EffectShapeCircle(state.value1.ToIFloat(), state.value2.ToIFloat(),
                        state.arc.ToIFloat(), state.spread.ToIEffectShapeSpread());
                case EffectShapeType.Rectangle:
                    return new EffectShapeRectangle(state.vector1.ToIVector2());
                case EffectShapeType.Line:
                    return new EffectShapeLine(state.vector1.ToIVector2(), state.vector2.ToIVector2(),
                        state.spread.ToIEffectShapeSpread());
                case EffectShapeType.Cone:
                    return new EffectShapeCone(state.value1.ToIFloat(), state.value2.ToIFloat(),
                        state.arc.ToIFloat(), state.height.ToIFloat(), state.spread.ToIEffectShapeSpread());
                case EffectShapeType.Torus:
                    return new EffectShapeTorus(state.value1.ToIFloat(), state.value2.ToIFloat(),
                        state.arc.ToIFloat(), state.spread.ToIEffectShapeSpread());
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        public static IEffectShapeSpread ToIEffectShapeSpread(this EffectShapeSpreadState state)
        {
            switch (state.type)
            {
                case EffectShapeSpreadType.Random:
                    return new EffectShapeSpreadRandom(state.spread.ToIFloat());
                case EffectShapeSpreadType.Loop:
                    return new EffectShapeSpreadLoop(state.spread.ToIFloat(), state.speed.ToIFloat());
                case EffectShapeSpreadType.PingPong:
                    return new EffectShapeSpreadPingPong(state.spread.ToIFloat(), state.speed.ToIFloat());
                case EffectShapeSpreadType.Sine:
                    return new EffectShapeSpreadSine();
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        public static IEffectAngle ToIEffectAngle(this EffectAngleState state)
        {
            switch (state.type)
            {
                case EffectAngleType.Value:
                    return new EffectAngleValue(state.angleA.ToIFloat());
                case EffectAngleType.CurvesOverLife:
                    return new EffectAngleCurvesOverLife(state.curve.ToCurveValue());
                case EffectAngleType.CurvesBySpeed:
                    return new EffectAngleCurvesBySpeed(state.curve.ToCurveValue(), state.speedRange.ToIVector2());
                case EffectAngleType.RandomUniform:
                    return new EffectAngleRandomUniform(state.angleA.ToIFloat(), state.angleB.ToIFloat());
                case EffectAngleType.RandomPerComponent:
                    return new EffectAngleRandomPerComponent(state.angleA.ToIFloat(), state.angleB.ToIFloat());
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        public static IEffectScale ToIEffectScale(this EffectScaleState state)
        {
            switch (state.type)
            {
                case EffectScaleType.Value:
                    return new EffectScaleValue(state.scaleA.ToIVector2());
                case EffectScaleType.CurvesOverLife:
                    return new EffectScaleCurvesOverLife(state.curveX.ToCurveValue(), state.curveY.ToCurveValue());
                case EffectScaleType.CurvesBySpeed:
                    return new EffectScaleCurvesBySpeed(state.curveX.ToCurveValue(), state.curveY.ToCurveValue(), state.scaleA.ToIVector2());
                case EffectScaleType.RandomUniform:
                    return new EffectScaleRandomUniform(state.scaleA.ToIVector2(), state.scaleB.ToIVector2());
                case EffectScaleType.RandomPerComponent:
                    return new EffectScaleRandomPerComponent(state.scaleA.ToIVector2(), state.scaleB.ToIVector2());
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        public static IEffectColor ToIEffectColor(this EffectColorState state)
        {
            switch (state.type)
            {
                case EffectColorType.Value:
                    return new EffectColorValue(state.colorA.ToIColor());
                case EffectColorType.GradientOverLife:
                    return new EffectColorGradientOverLife(state.gradient.ToGradientValue());
                case EffectColorType.GradientBySpeed:
                    return new EffectColorGradientBySpeed(state.gradient.ToGradientValue(), state.speedRange.ToIVector2());
                case EffectColorType.RandomUniform:
                    return new EffectColorRandomUniform(state.colorA.ToIColor(), state.colorB.ToIColor());
                case EffectColorType.RandomPerComponent:
                    return new EffectColorRandomPerComponent(state.colorA.ToIColor(), state.colorB.ToIColor());
                case EffectColorType.GradientRandom:
                    return new EffectColorGradientRandom(state.gradient.ToGradientValue());
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        public static IColor4 ToIColor(this Color4State state)
        {
            switch (state.GetStateType())
            {
                case ColorType.Value:
                    var v = state.GetValue();
                    return new Color4Value(v.x, v.y, v.z, v.w);
                case ColorType.ThemeRef:
                    return new Color4ThemeRef(state.GetAdditional());
                case ColorType.RandomMinMax:
                    var min = state.GetValue();
                    var max = state.GetValue2();
                    return new Color4MinMax(min.x, min.y, min.z, min.w, max.x, max.y, max.z, max.w);
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        public static CurveValue ToCurveValue(this CurveState state)
        {
            var keys = new List<CurveKeyframeValue>(state.Length);
            for (var i = 0; i < state.Length; i++)
            {
                var key = state.Get(i);
                keys.Add(new CurveKeyframeValue(key.time, key.value, key.weightedMode, key.tangentMode,
                    key.inTangent, key.outTangent, key.inWeight, key.outWeight));
            }
            return new CurveValue(keys, state.PreWrapMode, state.PostWrapMode);
        }

        public static GradientValue ToGradientValue(this GradientState state)
        {
            var colorKeys = new List<GradientColorKeyValue>(state.ColorLength);
            for (var i = 0; i < state.ColorLength; i++)
            {
                var key = state.GetColor(i);
                var color = key.colorHDR;
                colorKeys.Add(new GradientColorKeyValue(new Color4Value(color.x, color.y, color.z, color.w), key.time));
            }
            var alphaKeys = new List<GradientAlphaKeyValue>(state.AlphaLength);
            for (var i = 0; i < state.AlphaLength; i++)
            {
                var key = state.GetAlpha(i);
                alphaKeys.Add(new GradientAlphaKeyValue { Alpha = key.alpha, Time = key.time });
            }
            return new GradientValue(colorKeys, alphaKeys, state.Mode, state.ColorSpace);
        }
    }
}
