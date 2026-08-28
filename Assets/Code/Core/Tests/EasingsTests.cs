using System;
using System.Collections.Generic;
using BH.Core.Utils;
using BH.SDK.Models.Enums;
using NUnit.Framework;

namespace BH.Core.Tests
{
    // THE INTERPOLATION CURVE OF EVERY KEYFRAME IN THE GAME, and until now nothing asserted a line
    // of it. FrameMath.GetLerpT hands its normalized t to Easings.Get and uses whatever comes back,
    // so an ease that resolves wrongly does not throw, does not log and does not stop playback - it
    // simply plays the level differently, on every object using that ease, forever.
    //
    // Get's switch ends in a `_ => 0f` default arm, which is why Get_AtOne_IsOne is written over
    // EVERY enum member rather than over a hand-picked list: an EaseType added to the enum and
    // forgotten here falls into that arm and pins every keyframe pair using it to its START value.
    // Nothing else in the project would notice - the value is legal, the frame renders, and the
    // object just stops moving. That test IS the dispatch guard; keep it enumerating the enum.

    public class EasingsTests
    {
        // Generous next to the numbers involved (all in [0, 1]) and deliberately so: the point of
        // every assert here is the SHAPE of the curve, never the last bits of a float.
        private const float Tolerance = 1e-4f;

        private static IEnumerable<EaseType> AllEases => (EaseType[])Enum.GetValues(typeof(EaseType));

        // In/Out pairs are reflections of each other through the point (0.5, 0.5) - Out(x) is
        // 1 - In(1 - x) - and that identity is what "Out" means. Back is in the list because its
        // overshoot has to mirror too; Elastic is not, since its own definition special-cases the
        // two endpoints and the reflection of a special case is not one.
        private static IEnumerable<TestCaseData> MirroredPairs()
        {
            yield return new TestCaseData(EaseType.InSine, EaseType.OutSine);
            yield return new TestCaseData(EaseType.InQuad, EaseType.OutQuad);
            yield return new TestCaseData(EaseType.InCubic, EaseType.OutCubic);
            yield return new TestCaseData(EaseType.InQuart, EaseType.OutQuart);
            yield return new TestCaseData(EaseType.InQuint, EaseType.OutQuint);
            yield return new TestCaseData(EaseType.InExpo, EaseType.OutExpo);
            yield return new TestCaseData(EaseType.InCirc, EaseType.OutCirc);
            yield return new TestCaseData(EaseType.InBack, EaseType.OutBack);
        }

        // An InOut curve is symmetric about (0.5, 0.5): f(x) + f(1 - x) == 1. Expo is included but
        // sampled away from the endpoints, where its own x == 0 / x ~= 1 branches take over.
        private static IEnumerable<EaseType> SymmetricInOutEases()
        {
            yield return EaseType.InOutSine;
            yield return EaseType.InOutQuad;
            yield return EaseType.InOutCubic;
            yield return EaseType.InOutQuart;
            yield return EaseType.InOutQuint;
            yield return EaseType.InOutExpo;
            yield return EaseType.InOutBack;
        }

        [Test]
        [TestCaseSource(nameof(AllEases))]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Get_AtZero_IsZero(EaseType ease)
        {
            Assert.AreEqual(0f, Easings.Get(0f, ease), Tolerance);
        }

        /// <summary> Doubles as the dispatch guard - a missing switch case returns 0 here. </summary>
        [Test]
        [TestCaseSource(nameof(AllEases))]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Get_AtOne_IsOne(EaseType ease)
        {
            Assert.AreEqual(1f, Easings.Get(1f, ease), Tolerance);
        }

        [Test]
        [TestCaseSource(nameof(MirroredPairs))]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Get_OutVariant_IsTheInVariantMirrored(EaseType inEase, EaseType outEase)
        {
            for (var step = 0; step <= 20; step++)
            {
                var x = step / 20f;
                var mirrored = 1f - Easings.Get(1f - x, inEase);
                Assert.AreEqual(mirrored, Easings.Get(x, outEase), Tolerance, "at x = " + x);
            }
        }

        [Test]
        [TestCaseSource(nameof(SymmetricInOutEases))]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Get_InOutVariant_IsSymmetricAboutTheMiddle(EaseType ease)
        {
            // Endpoints excluded: InOutExpo answers x == 0 and x ~= 1 from its own branches.
            for (var step = 1; step < 20; step++)
            {
                var x = step / 20f;
                var sum = Easings.Get(x, ease) + Easings.Get(1f - x, ease);
                Assert.AreEqual(1f, sum, Tolerance, "at x = " + x);
            }
        }

        // Constant is the "no interpolation" ease - a key holds its own value until the playhead
        // reaches the next key, then jumps. Floor is how that is spelled, so everything below 1
        // resolves to the LOWER keyframe and only the boundary itself flips.

        /// <summary> Constant floors, so a pair of keys never blends - it switches at the far end. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetConstant_HoldsTheLowerKeyframeUntilTheNextOne()
        {
            Assert.AreEqual(0f, Easings.Get(0.01f, EaseType.Constant), Tolerance);
            Assert.AreEqual(0f, Easings.Get(0.5f, EaseType.Constant), Tolerance);
            Assert.AreEqual(0f, Easings.Get(0.999f, EaseType.Constant), Tolerance);
            Assert.AreEqual(1f, Easings.Get(1f, EaseType.Constant), Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetLinear_IsTheIdentity()
        {
            for (var step = 0; step <= 10; step++)
            {
                var x = step / 10f;
                Assert.AreEqual(x, Easings.Get(x, EaseType.Linear), Tolerance);
            }
        }

        // Back and Elastic leave [0, 1] ON PURPOSE - that overshoot is the whole effect, and a
        // "fix" clamping every ease into the unit range would silently flatten both families into
        // their neighbours. Pinned so that clamp cannot be added without a red test.

        /// <summary> The In half of both overshooting families pulls back before it starts. </summary>
        [Test]
        [TestCase(EaseType.InBack)]
        [TestCase(EaseType.InElastic)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Get_InOvershootingEases_DipBelowZero(EaseType ease)
        {
            var min = float.PositiveInfinity;
            for (var step = 0; step <= 100; step++)
                min = Math.Min(min, Easings.Get(step / 100f, ease));

            Assert.Less(min, 0f);
        }

        /// <summary> The Out half overshoots its target before settling on it. </summary>
        [Test]
        [TestCase(EaseType.OutBack)]
        [TestCase(EaseType.OutElastic)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Get_OutOvershootingEases_RiseAboveOne(EaseType ease)
        {
            var max = float.NegativeInfinity;
            for (var step = 0; step <= 100; step++)
                max = Math.Max(max, Easings.Get(step / 100f, ease));

            Assert.Greater(max, 1f);
        }

        // Every ease that is NOT one of the two overshooting families has to stay inside the unit
        // range across the whole sweep: a t outside [0, 1] on a colour track resolves to a colour
        // nobody authored, and on a position track to a point past the keyframe.
        [Test]
        [TestCaseSource(nameof(AllEases))]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Get_NonOvershootingEases_StayInsideTheUnitRange(EaseType ease)
        {
            if (IsOvershooting(ease)) Assert.Pass("Back/Elastic overshoot by design.");

            for (var step = 0; step <= 100; step++)
            {
                var x = step / 100f;
                var value = Easings.Get(x, ease);
                Assert.GreaterOrEqual(value, -Tolerance, "at x = " + x);
                Assert.LessOrEqual(value, 1f + Tolerance, "at x = " + x);
            }
        }

        private static bool IsOvershooting(EaseType ease) => ease
            is EaseType.InBack or EaseType.OutBack or EaseType.InOutBack
            or EaseType.InElastic or EaseType.OutElastic or EaseType.InOutElastic;
    }
}
