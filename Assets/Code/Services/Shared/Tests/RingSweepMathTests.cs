using BH.Services.Shared.Avatars;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    // The sweep is what replaces a circular progress bar, which nothing in the content path can draw
    // - so the reading it carries has to be exact at both ends: a shield ring that stops short of
    // the body reads as grace still left, and one that overshoots reads as the body shrinking.

    /// <summary>
    /// <see cref="RingSweepMath"/>: the contracting shield ring and the expanding ping ring.
    /// </summary>
    public class RingSweepMathTests
    {
        private const float Tolerance = 0.0001f;

        [TestCase(0f)]
        [TestCase(0.5f)]
        [TestCase(0.999f)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void InsideTheWindow_TheSweepRuns(float elapsed)
        {
            Assert.IsTrue(RingSweepMath.TryGetProgress(elapsed, 1f, out var t));
            Assert.AreEqual(elapsed, t, Tolerance);
        }

        // A duration of 0 is the off switch and has to answer "not running" rather than divide - the
        // same shape AvatarController.IsInvulnerable gives the dash window.

        [TestCase(0f, 0f)]
        [TestCase(1f, 0f)]
        [TestCase(1f, 1f)]
        [TestCase(2f, 1f)]
        [TestCase(-0.1f, 1f)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void OutsideTheWindow_TheSweepIsOff(float elapsed, float duration)
        {
            Assert.IsFalse(RingSweepMath.TryGetProgress(elapsed, duration, out var t));
            Assert.AreEqual(0f, t, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Radius_HitsBothBoundsExactly()
        {
            Assert.AreEqual(RingSweepMath.ShieldStartRadius,
                RingSweepMath.Radius(0f, RingSweepMath.ShieldStartRadius, RingSweepMath.ShieldEndRadius), Tolerance);
            Assert.AreEqual(RingSweepMath.ShieldEndRadius,
                RingSweepMath.Radius(1f, RingSweepMath.ShieldStartRadius, RingSweepMath.ShieldEndRadius), Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ShieldRadius_ContractsMonotonically_AndNeverPassesTheBody()
        {
            var previous = float.MaxValue;
            for (var step = 0; step <= 20; step++)
            {
                var radius = RingSweepMath.Radius(step / 20f,
                    RingSweepMath.ShieldStartRadius, RingSweepMath.ShieldEndRadius);

                Assert.Less(radius, previous, $"step {step}");
                Assert.GreaterOrEqual(radius, RingSweepMath.ShieldEndRadius, $"step {step}");
                previous = radius;
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void PingRadius_ExpandsMonotonically()
        {
            var previous = float.MinValue;
            for (var step = 0; step <= 20; step++)
            {
                var radius = RingSweepMath.Radius(step / 20f,
                    RingSweepMath.PingStartRadius, RingSweepMath.PingEndRadius);

                Assert.Greater(radius, previous, $"step {step}");
                previous = radius;
            }
        }

        // Past the end the caller has already been told the sweep is off, but the clamp is what
        // stops a radius from running away if anything ever asks anyway.

        [TestCase(-1f, RingSweepMath.ShieldStartRadius)]
        [TestCase(2f, RingSweepMath.ShieldEndRadius)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Radius_ClampsOutsideTheSweep(float t, float expected)
            => Assert.AreEqual(expected,
                RingSweepMath.Radius(t, RingSweepMath.ShieldStartRadius, RingSweepMath.ShieldEndRadius), Tolerance);

        [TestCase(0f, 1f)]
        [TestCase(0.25f, 0.75f)]
        [TestCase(1f, 0f)]
        [TestCase(2f, 0f)]
        [TestCase(-1f, 1f)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Fade_StartsFull_AndEndsAtNothing(float t, float expected)
            => Assert.AreEqual(expected, RingSweepMath.Fade(t), Tolerance);
    }
}
