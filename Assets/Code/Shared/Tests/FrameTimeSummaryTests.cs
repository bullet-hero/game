using System;
using System.Collections.Generic;
using BH.Shared.Utils;
using NUnit.Framework;

namespace BH.Shared.Tests
{
    [TestFixture]
    public class FrameTimeSummaryTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_Empty_ReturnsZeroes()
        {
            var summary = FrameTimeSummary.Resolve(new List<float>(), new List<float>());

            Assert.AreEqual(0, summary.Count);
            Assert.AreEqual(0f, summary.Fps);
            Assert.AreEqual(0f, summary.MaxMs);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_NullArguments_Throw()
        {
            Assert.Throws<ArgumentNullException>(() => FrameTimeSummary.Resolve(null, new List<float>()));
            Assert.Throws<ArgumentNullException>(() => FrameTimeSummary.Resolve(new List<float>(), null));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Resolve_OneHundredRisingFrames_ReportsNearestRankPercentiles()
        {
            // 0.5 ms .. 99.5 ms, half a millisecond off every threshold so float rounding cannot
            // decide a count: the nearest-rank p50 is the 50th sample, p95 the 95th, p99 the 99th.
            var samples = new List<float>();
            for (var i = 1; i <= 100; i++) samples.Add((i - 0.5f) / 1000f);

            var summary = FrameTimeSummary.Resolve(samples, new List<float>());

            Assert.AreEqual(100, summary.Count);
            Assert.AreEqual(50f, summary.AverageMs, 1e-3f);
            Assert.AreEqual(49.5f, summary.MedianMs, 1e-3f);
            Assert.AreEqual(94.5f, summary.P95Ms, 1e-3f);
            Assert.AreEqual(98.5f, summary.P99Ms, 1e-3f);
            Assert.AreEqual(99.5f, summary.MaxMs, 1e-3f);
            Assert.AreEqual(80, summary.Slow);    // 20.5 .. 99.5
            Assert.AreEqual(67, summary.Hitches); // 33.5 .. 99.5
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Resolve_SameAverage_TellsSmoothFromTorn()
        {
            // The case the percentiles exist for: equal averages, one run smooth and one torn.
            var smooth = new List<float>();
            var torn = new List<float>();
            for (var i = 0; i < 60; i++) smooth.Add(0.022f);
            for (var i = 0; i < 50; i++) torn.Add(0.0164f);
            for (var i = 0; i < 10; i++) torn.Add(0.05f);

            var scratch = new List<float>();
            var a = FrameTimeSummary.Resolve(smooth, scratch);
            var b = FrameTimeSummary.Resolve(torn, scratch);

            Assert.AreEqual(a.AverageMs, b.AverageMs, 1e-2f);
            Assert.AreEqual(0, a.Hitches);
            Assert.AreEqual(10, b.Hitches);
            Assert.Less(b.MedianMs, a.MedianMs);
            Assert.Greater(b.P95Ms, a.P95Ms);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_LeavesSamplesUnsorted()
        {
            var samples = new List<float> { 0.03f, 0.01f, 0.02f };

            FrameTimeSummary.Resolve(samples, new List<float>());

            CollectionAssert.AreEqual(new[] { 0.03f, 0.01f, 0.02f }, samples);
        }
    }
}
