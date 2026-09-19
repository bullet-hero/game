using BH.SDK.Models.Enums.Values;
using BH.SDK.Models.Values;
using BH.Shared.Utils;
using NUnit.Framework;

namespace BH.Shared.Tests
{
    // A HERMITE SEGMENT IS FOUR NUMBERS AND ONE EASY MISTAKE. The basis functions are standard, so
    // what is worth pinning is the part this implementation had to decide for itself: tangents are
    // dValue/dTime, so they have to be scaled by the segment's own time span to mean anything in the
    // normalized [0,1] domain the basis works in. Drop that scale and the curve still passes through
    // both endpoints, still looks like a curve, and is wrong everywhere in between - by a factor
    // equal to the segment's length, which is 1 in every hand-written test that uses times 0 and 1.
    // Every test here that could use a unit-length segment deliberately does not.
    //
    // The other decision is the degenerate one: two keys at the same time have no segment to
    // interpolate across, and the implementation answers with the first key's value rather than
    // dividing by zero.

    /// <summary> CurveMath.Evaluate: the endpoints, the tangent scaling that only shows on a
    /// non-unit segment, and the zero-length case. </summary>
    public class CurveMathTests
    {
        private const float Tolerance = 1e-4f;

        private static CurveKeyframeValue Key(float time, float value, float inTangent = 0f,
            float outTangent = 0f)
            => new(time, value) { InTangent = inTangent, OutTangent = outTangent };

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Evaluate_AtEitherEnd_IsThatKeysOwnValue()
        {
            var a = Key(2f, 10f, outTangent: 3f);
            var b = Key(6f, 40f, inTangent: -7f);

            Assert.AreEqual(10f, CurveMath.Evaluate(a, b, 2f), Tolerance);
            Assert.AreEqual(40f, CurveMath.Evaluate(a, b, 6f), Tolerance);
        }

        // Flat tangents on both sides make the segment a smoothstep, which has an exact midpoint -
        // and the segment is four seconds long on purpose, so a missing dt scale would not cancel.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Evaluate_WithFlatTangents_IsSmoothstepBetweenTheValues()
        {
            var a = Key(2f, 0f);
            var b = Key(6f, 100f);

            Assert.AreEqual(50f, CurveMath.Evaluate(a, b, 4f), Tolerance, "midpoint");
            Assert.AreEqual(15.625f, CurveMath.Evaluate(a, b, 3f), Tolerance, "quarter");
            Assert.AreEqual(84.375f, CurveMath.Evaluate(a, b, 5f), Tolerance, "three quarters");
        }

        // THE TANGENT-SCALING TEST. A tangent is dValue/dTime, so a segment twice as long has to
        // bend twice as far for the same tangent number. Two segments carrying identical values and
        // identical tangents, differing only in duration, must therefore NOT agree at their
        // midpoints - and an implementation that forgot the dt factor makes them agree exactly.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Evaluate_ScalesTangentsByTheSegmentsOwnDuration()
        {
            // Only the OUT tangent is set, deliberately: with equal in and out tangents the two
            // basis terms are exact negatives at the midpoint and cancel, so a symmetric pair would
            // read zero on both segments and the test would pass no matter what the scaling did.
            var shortStart = Key(0f, 0f, outTangent: 1f);
            var shortEnd = Key(1f, 0f);

            var longStart = Key(0f, 0f, outTangent: 1f);
            var longEnd = Key(4f, 0f);

            var shortMid = CurveMath.Evaluate(shortStart, shortEnd, 0.5f);
            var longMid = CurveMath.Evaluate(longStart, longEnd, 2f);

            Assert.AreNotEqual(shortMid, longMid,
                "the tangents were not scaled by the segment duration - a longer segment must bend " +
                "further for the same dValue/dTime");

            // Exactly four times as far, because the basis is linear in dt.
            Assert.AreEqual(shortMid * 4f, longMid, Tolerance);
        }

        // A rising out-tangent has to leave the first key going UP even when the second key is lower,
        // which is the shape an overshoot has and the one a sign error destroys.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Evaluate_HonoursTheDirectionEachTangentPointsIn()
        {
            var a = Key(0f, 0f, outTangent: 10f);
            var b = Key(2f, 0f, inTangent: 10f);

            Assert.Greater(CurveMath.Evaluate(a, b, 0.2f), 0f, "it left the first key going down");
            Assert.Less(CurveMath.Evaluate(a, b, 1.8f), 0f, "it reached the second key going down");
        }

        // Two keys on one frame is legal authored data - the editor cannot always stop it - so the
        // answer is the first key's value rather than a division by zero.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Evaluate_AcrossAZeroLengthSegment_IsTheFirstKeysValue()
        {
            var a = Key(3f, 11f, outTangent: 5f);
            var b = Key(3f, 99f, inTangent: -5f);

            var value = CurveMath.Evaluate(a, b, 3f);

            Assert.AreEqual(11f, value, Tolerance);
            Assert.IsFalse(float.IsNaN(value), "a zero-length segment divided by its own duration");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Evaluate_IsMonotonicBetweenFlatKeys()
        {
            var a = Key(0f, 0f);
            var b = Key(10f, 100f);

            var previous = float.NegativeInfinity;
            for (var time = 0f; time <= 10f; time += 0.5f)
            {
                var value = CurveMath.Evaluate(a, b, time);
                Assert.GreaterOrEqual(value, previous, $"the curve fell back at t = {time}");
                previous = value;
            }
        }
        #region Weights

        // A WEIGHT OF ONE THIRD IS THE UNWEIGHTED CURVE, exactly, and that is the load-bearing fact
        // of the whole weighted path: it is why ticking "weighted" on a key moves nothing on screen,
        // why CurveMath can keep a cheap Hermite branch for the common case, and why the Bezier
        // solve can be trusted at all - if these two disagreed, one of the two forms would be wrong.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Evaluate_WeightedAtOneThird_MatchesTheUnweightedCurve()
        {
            for (var time = 0f; time <= 4f; time += 0.25f)
            {
                var plain = CurveMath.Evaluate(
                    Key(0f, 0f, outTangent: 2f), Key(4f, 10f, inTangent: -1f), time);

                var weighted = CurveMath.Evaluate(
                    Weighted(Key(0f, 0f, outTangent: 2f), CurveMath.DefaultWeight, CurveMath.DefaultWeight),
                    Weighted(Key(4f, 10f, inTangent: -1f), CurveMath.DefaultWeight, CurveMath.DefaultWeight),
                    time);

                Assert.AreEqual(plain, weighted, Tolerance, $"they parted company at t = {time}");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Evaluate_Weighted_StillPassesThroughBothKeys()
        {
            var a = Weighted(Key(1f, 5f, outTangent: 4f), 0.9f, 0.9f);
            var b = Weighted(Key(7f, -3f, inTangent: 2f), 0.1f, 0.1f);

            Assert.AreEqual(5f, CurveMath.Evaluate(a, b, 1f), Tolerance);
            Assert.AreEqual(-3f, CurveMath.Evaluate(a, b, 7f), Tolerance);
        }

        // A LONGER OUT HANDLE HOLDS THE CURVE NEAR ITS OWN SLOPE FOR LONGER, which is the entire
        // point of a weight and the one thing a reader can check by eye. Both keys are flat here, so
        // the tangent is not what moves the value - only the reach is.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Evaluate_ALongerOutWeight_KeepsTheCurveLowerForLonger()
        {
            var shortOut = CurveMath.Evaluate(
                Weighted(Key(0f, 0f), CurveMath.DefaultWeight, CurveMath.DefaultWeight),
                Weighted(Key(4f, 10f), CurveMath.DefaultWeight, CurveMath.DefaultWeight), 2f);

            var longOut = CurveMath.Evaluate(
                Weighted(Key(0f, 0f), CurveMath.DefaultWeight, 0.9f),
                Weighted(Key(4f, 10f), CurveMath.DefaultWeight, CurveMath.DefaultWeight), 2f);

            Assert.Less(longOut, shortOut);
        }

        // One side weighted and the other not is an ordinary authored state, not an edge case - the
        // unweighted side simply keeps its one-third reach.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Evaluate_OneSideWeighted_IsBetweenTheTwoSymmetricCurves()
        {
            var a = Key(0f, 0f);
            a.WeightedMode = CurveWeightedMode.Out;
            a.OutWeight = 0.8f;

            var value = CurveMath.Evaluate(a, Key(4f, 10f), 2f);

            Assert.Greater(value, 0f);
            Assert.Less(value, 10f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Evaluate_Weighted_IsMonotonicBetweenFlatKeys()
        {
            var a = Weighted(Key(0f, 0f), CurveMath.DefaultWeight, 0.95f);
            var b = Weighted(Key(10f, 100f), 0.05f, CurveMath.DefaultWeight);

            var previous = float.NegativeInfinity;
            for (var time = 0f; time <= 10f; time += 0.25f)
            {
                var value = CurveMath.Evaluate(a, b, time);
                Assert.GreaterOrEqual(value, previous - Tolerance, $"the curve fell back at t = {time}");
                previous = value;
            }
        }

        // A weight the editor cannot produce but a hand-edited or foreign file can. It must not
        // divide by anything or run the solve off the end of its own interval.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Evaluate_WeightsOutsideZeroToOne_AreClampedRatherThanTrusted()
        {
            var a = Weighted(Key(0f, 0f, outTangent: 1f), 0f, 5f);
            var b = Weighted(Key(4f, 10f, inTangent: 1f), -3f, 0f);

            var value = CurveMath.Evaluate(a, b, 2f);

            Assert.IsFalse(float.IsNaN(value));
            Assert.IsFalse(float.IsInfinity(value));
        }

        private static CurveKeyframeValue Weighted(CurveKeyframeValue key, float inWeight, float outWeight)
        {
            key.WeightedMode = CurveWeightedMode.Both;
            key.InWeight = inWeight;
            key.OutWeight = outWeight;
            return key;
        }

        #endregion
    }
}