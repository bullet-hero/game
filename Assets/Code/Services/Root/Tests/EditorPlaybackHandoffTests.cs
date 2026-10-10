using BH.Services.Shared;
using NUnit.Framework;

namespace BH.Services.Root.Tests
{
    // An uncaptured handoff answers with the level's own start and normal speed, never the run's numbers.
    public class EditorPlaybackHandoffTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Capture_ThenResolve_ReturnsBothValues()
        {
            var handoff = EditorPlaybackHandoff.Capture(12.5f, 0.25f);

            handoff.Resolve(out var timeLevel, out var speedModifier);

            Assert.IsTrue(handoff.Captured);
            Assert.AreEqual(12.5f, timeLevel);
            Assert.AreEqual(0.25f, speedModifier);
        }

        // What an editor session that nothing captured for must come back to - never the run's own
        // numbers, which is the whole reason the bool exists rather than a nullable pair.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Default_IsUncaptured_AndResolvesToTheLevelStart()
        {
            var handoff = default(EditorPlaybackHandoff);

            handoff.Resolve(out var timeLevel, out var speedModifier);

            Assert.IsFalse(handoff.Captured);
            Assert.AreEqual(0f, timeLevel);
            Assert.AreEqual(1f, speedModifier);
        }

        // A zero speed means two different things on the two sides of the swap: the author parked
        // their own speed field there (keep it), or a checkpoint ramp was still falling when the run
        // was left (never let it through). The bool is what tells them apart.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ZeroSpeed_SurvivesOnlyWhenItWasCaptured()
        {
            EditorPlaybackHandoff.Capture(3f, 0f).Resolve(out _, out var authored);
            default(EditorPlaybackHandoff).Resolve(out _, out var uncaptured);

            Assert.AreEqual(0f, authored);
            Assert.AreEqual(1f, uncaptured);
        }

        // A value type carrying nothing shared: two captures taken at different moments of one
        // session answer with their own numbers, which is what lets the field simply be overwritten.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TwoCaptures_DoNotShareState()
        {
            var first = EditorPlaybackHandoff.Capture(1f, 1f);
            var second = EditorPlaybackHandoff.Capture(2f, 0.5f);

            first.Resolve(out var firstTime, out var firstSpeed);
            second.Resolve(out var secondTime, out var secondSpeed);

            Assert.AreEqual(1f, firstTime);
            Assert.AreEqual(1f, firstSpeed);
            Assert.AreEqual(2f, secondTime);
            Assert.AreEqual(0.5f, secondSpeed);
        }
    }
}
