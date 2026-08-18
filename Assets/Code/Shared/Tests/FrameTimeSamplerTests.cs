using System;
using BH.Shared.Utils;
using NUnit.Framework;

namespace BH.Shared.Tests
{
    [TestFixture]
    public class FrameTimeSamplerTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_Empty_ReturnsZeroes()
        {
            var stats = new FrameTimeSampler().Resolve();

            Assert.AreEqual(0, stats.Count);
            Assert.AreEqual(0f, stats.Average);
            Assert.AreEqual(0f, stats.Fps);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Constructor_NonPositiveArguments_Throw()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new FrameTimeSampler(0f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FrameTimeSampler(1f, 0));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Resolve_UniformSamples_AveragesThemAndReportsFps()
        {
            var sampler = new FrameTimeSampler();
            for (var i = 0; i < 30; i++)
                sampler.Add(1f / 60f);

            var stats = sampler.Resolve();

            Assert.AreEqual(30, stats.Count);
            Assert.AreEqual(1f / 60f, stats.Average, 1e-6f);
            Assert.AreEqual(60f, stats.Fps, 1e-3f);
            Assert.AreEqual(stats.Min, stats.Max, 1e-6f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Resolve_MixedSamples_ReportsMinAndMax()
        {
            var sampler = new FrameTimeSampler();
            sampler.Add(0.01f);
            sampler.Add(0.05f);
            sampler.Add(0.02f);

            var stats = sampler.Resolve();

            Assert.AreEqual(3, stats.Count);
            Assert.AreEqual(0.01f, stats.Min, 1e-6f);
            Assert.AreEqual(0.05f, stats.Max, 1e-6f);
            Assert.AreEqual(0.08f / 3f, stats.Average, 1e-6f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Add_InvalidSamples_AreIgnored()
        {
            var sampler = new FrameTimeSampler();
            sampler.Add(0f);
            sampler.Add(-1f);
            sampler.Add(float.NaN);
            sampler.Add(float.PositiveInfinity);

            Assert.AreEqual(0, sampler.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Add_BeyondWindow_DropsOldestSamples()
        {
            // 1/64 of a second a frame, so a one-second window holds exactly 64 of them and the
            // arithmetic is exact in binary - a decimal step would make the boundary sample's fate
            // depend on accumulated float error rather than on the rule under test.
            const float delta = 1f / 64f;

            var sampler = new FrameTimeSampler(1f);
            for (var i = 0; i < 500; i++)
                sampler.Add(delta);

            var stats = sampler.Resolve();

            Assert.AreEqual(64, stats.Count);
            Assert.AreEqual(delta, stats.Average, 1e-6f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Add_SingleFreezeLongerThanWindow_StaysVisible()
        {
            var sampler = new FrameTimeSampler(1f);
            for (var i = 0; i < 60; i++)
                sampler.Add(1f / 60f);
            sampler.Add(3f);

            var stats = sampler.Resolve();

            Assert.AreEqual(1, stats.Count);
            Assert.AreEqual(3f, stats.Max, 1e-6f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Add_BeyondSampleCap_ShortensTheWindowInsteadOfGrowing()
        {
            // Ten samples of capacity against a window that would hold a hundred: the cap wins and the
            // window silently covers the last ten frames only.
            var sampler = new FrameTimeSampler(1f, 10);
            for (var i = 0; i < 100; i++)
                sampler.Add(0.01f);

            Assert.AreEqual(10, sampler.Resolve().Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Clear_ForgetsEverything()
        {
            var sampler = new FrameTimeSampler();
            sampler.Add(0.01f);
            sampler.Clear();

            Assert.AreEqual(0, sampler.Count);
            Assert.AreEqual(0, sampler.Resolve().Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Resolve_LongRun_StaysAccurateAcrossManyWraps()
        {
            // The ring wraps thousands of times here - the running sum is only ever a trimming aid, and
            // Resolve recomputing it is what keeps a long session from drifting.
            var sampler = new FrameTimeSampler(1f, 128);
            for (var i = 0; i < 100_000; i++)
                sampler.Add(1f / 240f);

            var stats = sampler.Resolve();

            Assert.AreEqual(128, stats.Count);
            Assert.AreEqual(1f / 240f, stats.Average, 1e-6f);
            Assert.AreEqual(240f, stats.Fps, 1e-2f);
        }
    }
}
