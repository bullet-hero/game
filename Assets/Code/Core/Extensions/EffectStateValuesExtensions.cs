using System;
using System.Collections.Generic;
using BH.Core.Models.States;
using BH.SDK.Models.Effects;
using BH.SDK.Models.Enums.Effects;
using BH.SDK.Models.Enums.Values;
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
    /// mapping ever changes. Also includes the Color4State reverse converter (same reasoning as
    /// LevelStateValuesExtensions.ToIFloat/ToIVector2/ToIVector3, just for the effect-specific
    /// tagged types that live here instead). Curves and gradients are NOT converted back from
    /// state - they never went in; the caller reads them from LevelState's CurvesGroup and passes them
    /// to the three sub-shape converters that take one.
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
                    return new EffectShapeCircle(state.value1.ToIFloat(), state.height.ToIFloat(),
                        state.value2.ToIFloat(), state.arc.ToIFloat(), state.spread.ToIEffectShapeSpread());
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

        // The curve/gradient argument comes from CurvesGroup - a state no longer carries
        // one, so the caller reads it by EffectId and hands it in. Null is legitimate for a state
        // whose type has no curve, and the switch simply never looks at it there.

        public static IEffectAngle ToIEffectAngle(this EffectAngleState state, CurveValue curve)
        {
            switch (state.type)
            {
                case EffectAngleType.Value:
                    return new EffectAngleValue(state.angleA.ToIFloat());
                case EffectAngleType.CurvesOverLife:
                    return new EffectAngleCurvesOverLife(curve);
                case EffectAngleType.CurvesBySpeed:
                    return new EffectAngleCurvesBySpeed(curve, state.speedRange.ToIVector2());
                case EffectAngleType.RandomUniform:
                    return new EffectAngleRandomUniform(state.angleA.ToIFloat(), state.angleB.ToIFloat());
                case EffectAngleType.RandomPerComponent:
                    return new EffectAngleRandomPerComponent(state.angleA.ToIFloat(), state.angleB.ToIFloat());
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        public static IEffectScale ToIEffectScale(this EffectScaleState state,
            CurveValue curveX, CurveValue curveY)
        {
            switch (state.type)
            {
                case EffectScaleType.Value:
                    return new EffectScaleValue(state.scaleA.ToIVector2());
                case EffectScaleType.CurvesOverLife:
                    return new EffectScaleCurvesOverLife(curveX, curveY);
                case EffectScaleType.CurvesBySpeed:
                    return new EffectScaleCurvesBySpeed(curveX, curveY, state.scaleA.ToIVector2());
                case EffectScaleType.RandomUniform:
                    return new EffectScaleRandomUniform(state.scaleA.ToIVector2(), state.scaleB.ToIVector2());
                case EffectScaleType.RandomPerComponent:
                    return new EffectScaleRandomPerComponent(state.scaleA.ToIVector2(), state.scaleB.ToIVector2());
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        public static IEffectColor ToIEffectColor(this EffectColorState state, GradientValue gradient)
        {
            switch (state.type)
            {
                case EffectColorType.Value:
                    return new EffectColorValue(state.colorA.ToIColor());
                case EffectColorType.GradientOverLife:
                    return new EffectColorGradientOverLife(gradient);
                case EffectColorType.GradientBySpeed:
                    return new EffectColorGradientBySpeed(gradient, state.speedRange.ToIVector2());
                case EffectColorType.RandomUniform:
                    return new EffectColorRandomUniform(state.colorA.ToIColor(), state.colorB.ToIColor());
                case EffectColorType.RandomPerComponent:
                    return new EffectColorRandomPerComponent(state.colorA.ToIColor(), state.colorB.ToIColor());
                case EffectColorType.GradientRandom:
                    return new EffectColorGradientRandom(gradient);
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
                case ColorType.RandomMinMaxUniform:
                    var minUniform = state.GetValue();
                    var maxUniform = state.GetValue2();
                    return new Color4MinMaxUniform(minUniform.x, minUniform.y, minUniform.z, minUniform.w,
                        maxUniform.x, maxUniform.y, maxUniform.z, maxUniform.w);
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

    }
}
