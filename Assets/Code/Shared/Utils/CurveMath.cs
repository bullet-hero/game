using System.Runtime.CompilerServices;
using BH.SDK.Models.Enums.Values;
using BH.SDK.Models.Values;

namespace BH.Shared.Utils
{
    /// <summary>
    /// Cubic sampling between two CurveKeyframeValue keys - the editor's own preview of what a
    /// CurveValue does. Playback does not come through here: Core's LevelValuesExtensions.ToCurve
    /// hands the model to a real UnityEngine.AnimationCurve, so this exists to draw the same shape
    /// Unity will evaluate, and any disagreement between the two is a bug in this file.
    /// </summary>
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public static class CurveMath
    {
        // A tangent handle that is not weighted reaches exactly one third of the segment, which is
        // what makes the plain Hermite form below and the weighted Bezier form identical at this
        // value - the whole reason it is the default rather than some other number. Unity uses the
        // same one, so a curve round-tripping through AnimationCurve keeps its shape.
        public const float DefaultWeight = 1f / 3f;

        private const int SolveIterations = 12;
        private const float SolveEpsilon = 1e-6f;

        /// <summary> Curve height between two neighbouring keys. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Evaluate(CurveKeyframeValue a, CurveKeyframeValue b, float time)
        {
            var dt = b.Time - a.Time;
            var t = dt > 0f ? (time - a.Time) / dt : 0f;

            var weightedOut = (a.WeightedMode & CurveWeightedMode.Out) != 0;
            var weightedIn = (b.WeightedMode & CurveWeightedMode.In) != 0;

            // The unweighted case is the overwhelmingly common one and needs no solve at all, since
            // both handles reach DefaultWeight and the Bezier's own x(u) is then exactly u.
            if (!weightedOut && !weightedIn) return Hermite(a, b, dt, t);

            var w0 = weightedOut ? Clamp01(a.OutWeight) : DefaultWeight;
            var w1 = weightedIn ? Clamp01(b.InWeight) : DefaultWeight;

            return WeightedBezier(a, b, dt, t, w0, w1);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static float Hermite(CurveKeyframeValue a, CurveKeyframeValue b, float dt, float t)
        {
            var t2 = t * t;
            var t3 = t2 * t;

            // Standard Hermite basis functions - tangents are dValue/dTime, so they're scaled by
            // the segment's own time span (dt) to convert into the normalized [0,1] t domain.
            var h00 = 2f * t3 - 3f * t2 + 1f;
            var h10 = t3 - 2f * t2 + t;
            var h01 = -2f * t3 + 3f * t2;
            var h11 = t3 - t2;

            return h00 * a.Value + h10 * dt * a.OutTangent + h01 * b.Value + h11 * dt * b.InTangent;
        }

        // A WEIGHTED SEGMENT IS NOT A FUNCTION OF t ANY MORE, and that is the whole difficulty. With
        // both handles at one third the Bezier's x coordinate advances exactly as fast as its
        // parameter, so "the value at t" and "the value at parameter t" are the same question; move
        // a handle and they stop being, because the control points now sit at a different fraction
        // of the span than the parameter does. So the parameter u has to be SOLVED for from x.
        //
        // Newton from u = t, which starts inside the right basin for every legal weight (x(u) is
        // monotonic on [0,1] whenever both weights are in [0,1]) and converges in a handful of
        // steps; the bisection fallback below is what covers a derivative that has gone flat.
        private static float WeightedBezier(CurveKeyframeValue a, CurveKeyframeValue b,
            float dt, float t, float w0, float w1)
        {
            if (t <= 0f) return a.Value;
            if (t >= 1f) return b.Value;

            var x1 = w0;
            var x2 = 1f - w1;

            var u = SolveForX(t, x1, x2);

            var y0 = a.Value;
            var y1 = a.Value + a.OutTangent * w0 * dt;
            var y2 = b.Value - b.InTangent * w1 * dt;
            var y3 = b.Value;

            var iu = 1f - u;
            return iu * iu * iu * y0
                   + 3f * u * iu * iu * y1
                   + 3f * u * u * iu * y2
                   + u * u * u * y3;
        }

        private static float SolveForX(float x, float x1, float x2)
        {
            var u = x;

            for (var i = 0; i < SolveIterations; i++)
            {
                var iu = 1f - u;
                var value = 3f * u * iu * iu * x1 + 3f * u * u * iu * x2 + u * u * u - x;
                if (value > -SolveEpsilon && value < SolveEpsilon) return u;

                var slope = 3f * iu * iu * x1 + 6f * u * iu * (x2 - x1) + 3f * u * u * (1f - x2);
                if (slope < SolveEpsilon && slope > -SolveEpsilon) break;

                u -= value / slope;
                if (u < 0f) u = 0f;
                else if (u > 1f) u = 1f;
            }

            var low = 0f;
            var high = 1f;
            u = x;
            for (var i = 0; i < SolveIterations * 2; i++)
            {
                var iu = 1f - u;
                var value = 3f * u * iu * iu * x1 + 3f * u * u * iu * x2 + u * u * u;
                if (value > x) high = u;
                else low = u;
                u = (low + high) * 0.5f;
            }

            return u;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static float Clamp01(float value) => value < 0f ? 0f : value > 1f ? 1f : value;
    }
}