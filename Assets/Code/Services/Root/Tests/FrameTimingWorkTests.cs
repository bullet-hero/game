using BH.Services.Root.Utils;
using NUnit.Framework;
using UnityEngine;

namespace BH.Services.Root.Tests
{
    /// <summary> FrameTimingWork: the present wait comes out of the main thread time only where the main
    /// thread time holds it. </summary>
    public class FrameTimingWorkTests
    {
        // The first two rows are an Adreno 618's medians: there main + wait is the whole CPU frame.
        [TestCase(13.301, 20.297, 33.149, 13.301)]
        [TestCase(24.971, 7.857, 33.282, 24.971)]
        [TestCase(33.0, 20.0, 33.3, 13.0)]
        [TestCase(44.4, 0.03, 44.5, 44.4)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CpuMs_TakesTheWaitOutOnlyWhereMainHoldsIt(double main, double wait, double frame, double expected)
        {
            var timing = new FrameTiming
            {
                cpuMainThreadFrameTime = main,
                cpuMainThreadPresentWaitTime = wait,
                cpuFrameTime = frame,
            };

            Assert.AreEqual(expected, FrameTimingWork.CpuMs(timing), 1e-6);
        }
    }
}
