using BH.Services.Shared.Avatars;
using NUnit.Framework;
using Unity.Mathematics;

namespace BH.Services.Shared.Tests
{
    // THE TWO PROPERTIES THE RING CANNOT LOSE, and both are invisible in a screenshot until the one
    // run that breaks them: every count divides its life count exactly (or a single life would have
    // to light a fraction of a dot), and every count still reads as a circle (or the hitbox stops
    // being legible, which is the ring's first job). The launch screen can produce 0..16, so the
    // sweep below is the whole domain rather than a sample of it.

    /// <summary>
    /// <see cref="HitboxRingMath"/>: segment counts, the lit/dim split, and where a segment sits.
    /// </summary>
    public class HitboxRingMathTests
    {
        private const float Tolerance = 0.0001f;

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SegmentCount_DividesLifeCount_ForEveryLaunchableRun()
        {
            for (var lifeCount = 1; lifeCount <= 16; lifeCount++)
            {
                var count = HitboxRingMath.SegmentCount(lifeCount);
                Assert.AreEqual(0, count % lifeCount,
                    $"{count} segments cannot be split evenly between {lifeCount} lives");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SegmentCount_StaysInsideTheReadableBand()
        {
            for (var lifeCount = 1; lifeCount <= 16; lifeCount++)
            {
                var count = HitboxRingMath.SegmentCount(lifeCount);
                Assert.GreaterOrEqual(count, HitboxRingMath.MinSegments, $"lifeCount {lifeCount}");
                Assert.LessOrEqual(count, HitboxRingMath.MaxSegments, $"lifeCount {lifeCount}");
            }
        }

        // The numbers a reader can check by eye, so a change to the formula has to be deliberate.

        [TestCase(1, 20)]
        [TestCase(2, 20)]
        [TestCase(3, 21)]
        [TestCase(4, 20)]
        [TestCase(5, 20)]
        [TestCase(9, 27)]
        [TestCase(10, 20)]
        [TestCase(16, 32)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SegmentCount_IsTheDocumentedNumber(int lifeCount, int expected)
            => Assert.AreEqual(expected, HitboxRingMath.SegmentCount(lifeCount));

        // Immortality is the launch screen's own first option and it is NOT "no ring": the hitbox is
        // still worth drawing when nothing can spend it, so the ring exists and never dims.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Immortality_DrawsAFullRing()
        {
            var count = HitboxRingMath.SegmentCount(0);
            Assert.AreEqual(HitboxRingMath.ImmortalSegments, count);
            Assert.AreEqual(count, HitboxRingMath.LitCount(0, 0, count));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void LitCount_WalksFromFullToEmpty_InEqualSteps()
        {
            for (var lifeCount = 1; lifeCount <= 16; lifeCount++)
            {
                var count = HitboxRingMath.SegmentCount(lifeCount);
                var step = count / lifeCount;

                Assert.AreEqual(count, HitboxRingMath.LitCount(lifeCount, lifeCount, count),
                    $"lifeCount {lifeCount} starts dim");
                Assert.AreEqual(0, HitboxRingMath.LitCount(lifeCount, 0, count),
                    $"lifeCount {lifeCount} ends lit");

                for (var alive = 0; alive <= lifeCount; alive++)
                    Assert.AreEqual(alive * step, HitboxRingMath.LitCount(lifeCount, alive, count),
                        $"lifeCount {lifeCount}, {alive} alive");
            }
        }

        // GameCycleService reports lives LEFT and nothing stops a caller handing over a stale or
        // refilled number - the editor preview refills LifeCount every frame precisely so its avatar
        // cannot die. Out of range must clamp rather than light more segments than the ring has.

        [TestCase(-1, 0)]
        [TestCase(99, 21)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void LitCount_ClampsOutOfRangeLives(int lifeLeft, int expected)
            => Assert.AreEqual(expected, HitboxRingMath.LitCount(3, lifeLeft, 21));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SegmentPosition_StartsStraightUp_AndRunsClockwise()
        {
            var top = HitboxRingMath.SegmentPosition(0, 4);
            Assert.AreEqual(0f, top.x, Tolerance);
            Assert.AreEqual(HitboxRingMath.Radius, top.y, Tolerance);

            var right = HitboxRingMath.SegmentPosition(1, 4);
            Assert.AreEqual(HitboxRingMath.Radius, right.x, Tolerance);
            Assert.AreEqual(0f, right.y, Tolerance);
        }

        // The ring IS the collision circle, so every segment sits on it - a drift here would be the
        // ring lying about the one thing it exists to tell the truth about.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SegmentPosition_AlwaysSitsOnTheCollisionRadius()
        {
            const int count = 16;
            for (var i = 0; i < count; i++)
                Assert.AreEqual(HitboxRingMath.Radius,
                    math.length(HitboxRingMath.SegmentPosition(i, count)), Tolerance, $"segment {i}");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SegmentSize_ShrinksAsTheRingFills_AndNeverClosesTheGaps()
        {
            var previous = float.MaxValue;
            for (var count = HitboxRingMath.MinSegments; count <= HitboxRingMath.MaxSegments; count++)
            {
                var size = HitboxRingMath.SegmentSize(count);
                Assert.Less(size, previous, $"{count} segments");

                var spacing = 2f * math.PI * HitboxRingMath.Radius / count;
                Assert.Less(size, spacing, $"{count} segments touch");
                previous = size;
            }
        }
    }
}
