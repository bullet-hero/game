using BH.Services.Root.Services;
using NUnit.Framework;

namespace BH.Services.Root.Tests
{
    // The debounce is the half of LowMemoryService that can be wrong without anyone noticing until a
    // phone hangs: Android repeats onTrimMemory for as long as pressure lasts, and the sweep it
    // guards is a multi-hundred-millisecond stall. A window that never closes would answer one
    // warning and ignore a genuine second wave; one that never opens turns the warning into a hang.
    //
    // Static and time-taking, so the whole rule runs with no player and no clock - the shape
    // FullscreenToggleTests already exercises for the same reason.
    public class LowMemoryDebounceTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheFirstWarningOfASession_IsAlwaysAnswered()
        {
            Assert.IsTrue(LowMemoryService.ShouldSweep(float.NegativeInfinity, 0f),
                "nothing has been swept yet, so the seed must not read as a recent sweep");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AStormWithinTheWindow_CollapsesToOneSweep()
        {
            Assert.IsFalse(LowMemoryService.ShouldSweep(100f, 100f));
            Assert.IsFalse(LowMemoryService.ShouldSweep(100f, 100.5f));
            Assert.IsFalse(LowMemoryService.ShouldSweep(100f, 109.9f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ASecondWaveAfterTheWindow_IsAnsweredAgain()
        {
            Assert.IsTrue(LowMemoryService.ShouldSweep(100f, 110f), "the boundary itself counts");
            Assert.IsTrue(LowMemoryService.ShouldSweep(100f, 300f));
        }
    }
}
