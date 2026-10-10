using BH.Services.Root.Services;
using NUnit.Framework;

namespace BH.Services.Root.Tests
{
    // The gate: repeated onTrimMemory warnings answered once, a second wave later, never mid-run.
    public class LowMemoryDebounceTests
    {
        private const bool Playing = true;
        private const bool Stopped = false;

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheFirstWarningOfASession_IsAlwaysAnswered()
        {
            Assert.IsTrue(LowMemoryService.ShouldSweep(float.NegativeInfinity, 0f, Stopped),
                "nothing has been swept yet, so the seed must not read as a recent sweep");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AStormWithinTheWindow_CollapsesToOneSweep()
        {
            Assert.IsFalse(LowMemoryService.ShouldSweep(100f, 100f, Stopped));
            Assert.IsFalse(LowMemoryService.ShouldSweep(100f, 100.5f, Stopped));
            Assert.IsFalse(LowMemoryService.ShouldSweep(100f, 109.9f, Stopped));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ASecondWaveAfterTheWindow_IsAnsweredAgain()
        {
            Assert.IsTrue(LowMemoryService.ShouldSweep(100f, 110f, Stopped), "the boundary itself counts");
            Assert.IsTrue(LowMemoryService.ShouldSweep(100f, 300f, Stopped));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ARunningLevel_OutranksEveryOtherReasonToSweep()
        {
            Assert.IsFalse(LowMemoryService.ShouldSweep(float.NegativeInfinity, 0f, Playing),
                "the first warning of a session is still refused mid-run");
            Assert.IsFalse(LowMemoryService.ShouldSweep(100f, 300f, Playing),
                "and so is one arriving long after the debounce window closed");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AWarningHeldThroughALevel_StillRespectsTheWindowWhenItEnds()
        {
            // The whole point of one rule rather than two: the level ending re-asks BOTH questions,
            // so a sweep that happened nine seconds before the level stopped is still too recent.
            Assert.IsFalse(LowMemoryService.ShouldSweep(100f, 109f, Stopped));
            Assert.IsTrue(LowMemoryService.ShouldSweep(100f, 111f, Stopped));
        }
    }
}