using BH.SDK.Rules;
using BH.Services.GameEditor.VideoExport.Models;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    /// <summary> VideoExportTimeline: output frames against level time, and the settings it is
    /// built from. </summary>
    public class VideoExportTimelineTests
    {
        private const double Tolerance = 1e-9;

        private static VideoExportTimeline Whole(int frameDuration, int levelFps, int outFps, double preroll = 2) =>
            new(FrameRules.MinFrame, FrameRules.EndBoundaryOf(frameDuration), levelFps, outFps, preroll);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void WholeLevel_SameRate_HasOneOutputFramePerLevelFrame()
        {
            Assert.AreEqual(600, Whole(600, 60, 60).FrameCount);
        }

        [TestCase(600, 300)]
        [TestCase(601, 301)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void WholeLevel_HalfRate_HalvesRoundedUp(int frameDuration, int expected)
        {
            Assert.AreEqual(expected, Whole(frameDuration, 60, 30).FrameCount);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void StartingAtTheFirstFrame_HasNoPreroll()
        {
            var timeline = Whole(600, 60, 60);

            Assert.AreEqual(0d, timeline.StartTime, Tolerance);
            Assert.AreEqual(0d, timeline.PrerollTime, Tolerance);
            Assert.AreEqual(0, timeline.PrerollFrames);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CustomRange_StartsAtItsFrameAndKeepsTheLastFrameBeforeTheEnd()
        {
            // Frames 61..120 at 60 fps: one second, starting one second in.
            var timeline = new VideoExportTimeline(61, 121, 60, 60, 2);

            Assert.AreEqual(1d, timeline.StartTime, Tolerance);
            Assert.AreEqual(2d, timeline.EndTime, Tolerance);
            Assert.AreEqual(60, timeline.FrameCount);
            Assert.AreEqual(timeline.StartTime, timeline.TimeOf(0), Tolerance);
            Assert.Less(timeline.TimeOf(timeline.FrameCount - 1), timeline.EndTime);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Preroll_IsCappedByTheTimelineStartAndNeverGoesBelowZero()
        {
            var timeline = new VideoExportTimeline(31, 121, 60, 60, 2);

            Assert.AreEqual(0.5d, timeline.PrerollTime, Tolerance);
            Assert.AreEqual(30, timeline.PrerollFrames);
            Assert.AreEqual(0d, timeline.TimeOf(-timeline.PrerollFrames), Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TimeOf_IsComputedNotAccumulated()
        {
            var timeline = Whole(60 * 60 * 10, 60, 60);

            Assert.AreEqual(500d, timeline.TimeOf(30_000), Tolerance);
        }

        [TestCase(1920, 1080, 60, 2f, true)]
        [TestCase(1921, 1080, 60, 2f, false)]
        [TestCase(8, 8, 60, 2f, false)]
        [TestCase(1920, 1080, 0, 2f, false)]
        [TestCase(1920, 1080, 241, 2f, false)]
        [TestCase(1920, 1080, 60, 11f, false)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Settings_TryValidate(int width, int height, int fps, float preroll, bool valid)
        {
            var settings = VideoExportSettings.Default;
            settings.Width = width;
            settings.Height = height;
            settings.Fps = fps;
            settings.PrerollSeconds = preroll;

            Assert.AreEqual(valid, settings.TryValidate(out var key));
            Assert.AreEqual(valid, key == null);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Settings_CustomRange_MustBeNonEmpty()
        {
            var settings = VideoExportSettings.Default;
            settings.Range = VideoExportRange.Custom;
            settings.StartFrame = 10;
            settings.EndBoundary = 10;

            Assert.IsFalse(settings.TryValidate(out var key));
            Assert.AreEqual(VideoExportSettings.ErrorRangeKey, key);
        }

        [TestCase(24, 3)]
        [TestCase(30, 2)]
        [TestCase(50, 2)]
        [TestCase(59, 2)]
        [TestCase(60, 1)]
        [TestCase(144, 1)]
        [TestCase(1, 60)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Substeps_KeepTheSimulationAtSixtyHertzOrFiner(int fps, int expected)
        {
            var substeps = VideoExportSettings.SubstepsFor(fps);

            Assert.AreEqual(expected, substeps);
            Assert.GreaterOrEqual(fps * substeps, VideoExportSettings.MinSimulationRate);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SubstepTime_LandsOnEveryOutputFrame()
        {
            var timeline = new VideoExportTimeline(1, 61, 60, 24, 0d);

            for (var k = 0; k < timeline.FrameCount; k++)
                Assert.AreEqual(timeline.TimeOf(k), timeline.SubstepTimeOf((long)k * 3, 3), 1e-9);

            Assert.AreEqual(1d / 72d, timeline.SubstepTimeOf(1, 3), 1e-9);
        }
    }
}
