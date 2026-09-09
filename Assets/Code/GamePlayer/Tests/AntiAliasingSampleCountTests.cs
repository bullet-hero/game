using BH.GamePlayer.Utils;
using NUnit.Framework;

namespace BH.GamePlayer.Tests
{
    // MSAA IS THE PROJECT'S ANTI-ALIASING BECAUSE OF THE SHAPE REWORK, not by taste: level content
    // is per-shape baked geometry, so every edge that aliases is a real geometric edge - the one
    // case multisampling resolves exactly, at full sharpness, on every platform this ships to. Which
    // makes the sample count a number a player can see the effect of, and one the URP asset will
    // simply refuse if it is not 1, 2, 4 or 8.
    //
    // SNAPPING DOWN RATHER THAN TO THE NEAREST IS THE DECISION HERE, and it is a cost decision: MSAA
    // resolves per sample and its cost grows with transparent overdraw, so a device asked for 3 gets
    // 2 rather than being quietly given the more expensive 4. A phone that reports an odd number is
    // exactly the case this exists for.
    //
    // The floor is 1 and not 0: zero is not "no MSAA" to URP, it is an illegal value, and the
    // difference between the two only shows as a setting that refuses to apply.

    /// <summary> AntiAliasingUtils.SnapSampleCount: the nearest legal count at or below the one
    /// asked for, never below one. </summary>
    public class AntiAliasingSampleCountTests
    {
        [TestCase(1, 1)]
        [TestCase(2, 2)]
        [TestCase(4, 4)]
        [TestCase(8, 8)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ALegalCount_IsLeftAlone(int requested, int expected)
        {
            Assert.AreEqual(expected, AntiAliasingUtils.SnapSampleCount(requested));
        }

        // Down, never to the nearest: 3 is 2, not 4, because the wrong direction spends more than
        // the device asked for on the one setting whose cost grows with overdraw.
        [TestCase(3, 2)]
        [TestCase(5, 4)]
        [TestCase(6, 4)]
        [TestCase(7, 4)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AnIllegalCount_SnapsDownRatherThanToTheNearest(int requested, int expected)
        {
            Assert.AreEqual(expected, AntiAliasingUtils.SnapSampleCount(requested));
        }

        // The floor is one, because zero is not "off" to URP - it is a value it refuses.
        [TestCase(0)]
        [TestCase(-1)]
        [TestCase(int.MinValue)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NothingSnapsBelowOne(int requested)
        {
            Assert.AreEqual(1, AntiAliasingUtils.SnapSampleCount(requested));
        }

        [TestCase(9)]
        [TestCase(16)]
        [TestCase(int.MaxValue)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NothingSnapsAboveEight(int requested)
        {
            Assert.AreEqual(8, AntiAliasingUtils.SnapSampleCount(requested));
        }

        // Snapping is idempotent, which is what lets a caller run a stored value through it on every
        // apply without the number walking down a rung each time.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Snapping_IsIdempotent()
        {
            for (var requested = -4; requested <= 20; requested++)
            {
                var once = AntiAliasingUtils.SnapSampleCount(requested);
                Assert.AreEqual(once, AntiAliasingUtils.SnapSampleCount(once),
                    $"snapping {requested} twice moved it again");
            }
        }

        // Every answer is a power of two in [1, 8] - the whole legal set, stated as a property so a
        // new rung cannot be added without deciding what it means here.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EveryAnswer_IsALegalSampleCount()
        {
            for (var requested = -4; requested <= 20; requested++)
            {
                var snapped = AntiAliasingUtils.SnapSampleCount(requested);

                Assert.IsTrue(snapped is 1 or 2 or 4 or 8,
                    $"snapping {requested} produced {snapped}, which URP will refuse");
            }
        }

        // Monotone: asking for more never gets less, which is what makes a settings slider behave.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AskingForMore_NeverGetsLess()
        {
            var previous = 0;

            for (var requested = -4; requested <= 20; requested++)
            {
                var snapped = AntiAliasingUtils.SnapSampleCount(requested);
                Assert.GreaterOrEqual(snapped, previous, $"asking for {requested} lowered the count");
                previous = snapped;
            }
        }
    }
}
