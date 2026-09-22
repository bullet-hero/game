using BH.Core.Utils;
using NUnit.Framework;

namespace BH.Core.Tests
{
    // The threshold is the whole of the decision, and both ways of getting it wrong cost something
    // real: too eager and every level change reallocates eleven collections for nothing, too lax and
    // the session's floor stays at the heaviest level of the evening. The cases below are the two
    // shapes that actually happen - heavy to heavy, and heavy to light.
    public class LevelStateShrinkPolicyTests
    {
        private const int Recommended = 1000;

        [TestCase(0)]
        [TestCase(Recommended)]
        [TestCase(Recommended * 2)]
        [TestCase(Recommended * 4)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void BuffersTheNextLevelWillPlausiblyWant_AreKept(int current)
        {
            Assert.IsFalse(LevelStateShrinkPolicy.ShouldShrink(current, Recommended),
                "a level twice the recommended size is ordinary content, not a reason to reallocate");
        }

        [TestCase(Recommended * 4 + 1)]
        [TestCase(Recommended * 55)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void BuffersGrownFarPastAnyLevel_AreHandedBack(int current)
        {
            Assert.IsTrue(LevelStateShrinkPolicy.ShouldShrink(current, Recommended));
        }

        // A ResourceSettings with a zero capacity is misconfiguration rather than a state to honour,
        // and multiplying it would make the threshold zero - i.e. shrink always, including from
        // nothing to nothing. Answering off what is actually held keeps the degenerate case cheap.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AZeroRecommendation_ShrinksOnlyWhatIsActuallyHeld()
        {
            Assert.IsFalse(LevelStateShrinkPolicy.ShouldShrink(0, 0));
            Assert.IsTrue(LevelStateShrinkPolicy.ShouldShrink(1, 0));
        }

        // THE CASE THE DECISION MOVED FOR. Closing a heavy level and opening another one is a single
        // gesture, and a trim in the middle of it is undone by the build that follows - so the level
        // about to be built has to be part of the question, not just the recommended size.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void HeavyToHeavy_KeepsEverythingTheNextLevelWants()
        {
            const int heavy = Recommended * 55;

            Assert.IsTrue(LevelStateShrinkPolicy.ShouldShrink(heavy, Recommended),
                "with nothing following, those buffers are a floor under the whole session");
            Assert.IsFalse(LevelStateShrinkPolicy.ShouldShrink(heavy, Recommended, heavy),
                "but the level being built wants them, so trimming them is pure waste");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void HeavyToLight_StillHandsTheBuffersBack()
        {
            Assert.IsTrue(LevelStateShrinkPolicy.ShouldShrink(Recommended * 55, Recommended, 200));
        }

        // The next level is a FLOOR, never a ceiling: one that wants more than the recommendation is
        // the reason to keep what is held, and one that wants less must not make the threshold
        // stricter than the recommendation already makes it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ATinyNextLevel_DoesNotLowerTheThreshold()
        {
            Assert.IsFalse(LevelStateShrinkPolicy.ShouldShrink(Recommended * 4, Recommended, 1));
        }
    }
}
