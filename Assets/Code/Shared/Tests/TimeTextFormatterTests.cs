using BH.SDK.Models.Enums.Settings;
using BH.SDK.Rules;
using BH.Shared.Utils;
using NUnit.Framework;

namespace BH.Shared.Tests
{
    /// <summary>
    /// The two halves worth pinning: which components a step lets a label print (auto-precision),
    /// and that FrameUtils.ToTimeText's own shape survived being delegated here.
    /// </summary>
    public class TimeTextFormatterTests
    {
        // A timecode counts seconds from zero while the timeline counts frames from
        // FrameRules.MinFrame, so every frame here is given as ELAPSED frames and put on the
        // timeline by F - which is exactly the subtraction the formatter itself performs.
        private static int F(int elapsedFrames) => FrameRules.MinFrame + elapsedFrames;

        // ==================== Frames ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Format_Frames_IsTheBareIndex()
        {
            Assert.AreEqual($"{F(1275)}", TimeTextFormatter.Format(F(1275), 60, TimelineTimeFormat.Frames, 15));
            Assert.AreEqual($"{FrameRules.MinFrame}", TimeTextFormatter.Format(FrameRules.MinFrame, 60, TimelineTimeFormat.Frames, 1));
        }

        // ==================== Timecode ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Format_Timecode_IsMinutesAndSeconds()
        {
            Assert.AreEqual("0:21", TimeTextFormatter.Format(F(1275), 60, TimelineTimeFormat.Timecode, 60));
            Assert.AreEqual("1:00", TimeTextFormatter.Format(F(3600), 60, TimelineTimeFormat.Timecode, 60));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Format_Timecode_GrowsHoursOnlyWhenTheLevelReachesThem()
        {
            // 1:04:21 at 60 fps
            const int frame = (3600 + 4 * 60 + 21) * 60;
            Assert.AreEqual("1:04:21", TimeTextFormatter.Format(F(frame), 60, TimelineTimeFormat.Timecode, 60));
            Assert.AreEqual("59:59", TimeTextFormatter.Format(F(3599 * 60), 60, TimelineTimeFormat.Timecode, 60));
        }

        // ==================== Auto-precision ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Format_TimecodeFrames_PrintsTheFrameFieldOnlyBelowASecondOfStep()
        {
            Assert.AreEqual("0:21:15", TimeTextFormatter.Format(F(1275), 60, TimelineTimeFormat.TimecodeFrames, 15));

            // At a whole second of step the frame field is ":00" on every label and carries nothing.
            Assert.AreEqual("0:21", TimeTextFormatter.Format(F(1275), 60, TimelineTimeFormat.TimecodeFrames, 60));
            Assert.AreEqual("0:21", TimeTextFormatter.Format(F(1275), 60, TimelineTimeFormat.TimecodeFrames, 900));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Format_BarsBeats_FallsBackToTimecode()
        {
            Assert.AreEqual("0:21", TimeTextFormatter.Format(F(1275), 60, TimelineTimeFormat.BarsBeats, 60));
        }

        // ==================== Width ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Format_FixedWidth_PadsTheLeadingField()
        {
            Assert.AreEqual("00:21:15",
                TimeTextFormatter.Format(F(1275), 60, TimelineTimeFormat.TimecodeFrames, 1, fixedWidth: true));
            Assert.AreEqual("0:21:15",
                TimeTextFormatter.Format(F(1275), 60, TimelineTimeFormat.TimecodeFrames, 1));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FrameDigits_FollowTheFramerate()
        {
            // The width fits the field's LARGEST value, which is one below the framerate - the
            // field measures how far past the second the playhead is, so at 60 fps it reaches 59
            // and at 10 fps it reaches 9.
            Assert.AreEqual(2, TimeTextFormatter.FrameDigits(60));
            Assert.AreEqual(2, TimeTextFormatter.FrameDigits(24));
            Assert.AreEqual(1, TimeTextFormatter.FrameDigits(10));
            Assert.AreEqual(3, TimeTextFormatter.FrameDigits(1000));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Format_HighFramerate_PadsTheFrameFieldToItsWidth()
        {
            Assert.AreEqual("0:00:005",
                TimeTextFormatter.Format(F(5), 1000, TimelineTimeFormat.TimecodeFrames, 1));
        }

        // ==================== The readout's sub-second field ====================

        // The transport readout follows the level's CLOCK, which is only on the grid while the
        // level is paused - so this one takes seconds and not a frame. Milliseconds because a frame
        // NUMBER counts from one while a sub-second field measures from zero, and frame 60 beside
        // ".59" reads as one quantity contradicting itself.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FormatMillis_SpellsTheClockToTheMillisecond()
        {
            // What a paused playhead hands over: the instant each frame begins.
            Assert.AreEqual("0:00.000", TimeTextFormatter.FormatMillis(FrameUtils.ToTime(FrameRules.MinFrame, 60)));
            Assert.AreEqual("0:00.983", TimeTextFormatter.FormatMillis(FrameUtils.ToTime(F(59), 60)));

            // 60/60 arrives as 0.99999994 and must not spell 0:00.999.
            Assert.AreEqual("0:01.000", TimeTextFormatter.FormatMillis(FrameUtils.ToTime(F(60), 60)));

            // And what a running one does: anywhere between two frames.
            Assert.AreEqual("0:00.500", TimeTextFormatter.FormatMillis(0.5f));
            Assert.AreEqual("1:01.250", TimeTextFormatter.FormatMillis(61.25f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FormatMillis_FixedWidthPadsTheLeadingFieldAndHoursAppearOnlyWhenReached()
        {
            Assert.AreEqual("00:05.000", TimeTextFormatter.FormatMillis(5f, fixedWidth: true));
            Assert.AreEqual("0:05.000", TimeTextFormatter.FormatMillis(5f));
            Assert.AreEqual("1:04:21.000", TimeTextFormatter.FormatMillis(3861f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FormatMillis_NegativeOrZero_ReadsAsNothingElapsed()
        {
            Assert.AreEqual("0:00.000", TimeTextFormatter.FormatMillis(0f));
            Assert.AreEqual("0:00.000", TimeTextFormatter.FormatMillis(-1f));
        }

        // ==================== Bars ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FormatBars_DropsTheBeatWhenItCarriesNothing()
        {
            Assert.AreEqual("11.3", TimeTextFormatter.FormatBars(11, 3, withBeat: true));
            Assert.AreEqual("11", TimeTextFormatter.FormatBars(11, 3, withBeat: false));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ForReadout_TurnsBarsIntoTheFinestTimeFormat()
        {
            // A playhead sits between beats, so it cannot honestly name one.
            Assert.AreEqual(TimelineTimeFormat.TimecodeFrames,
                TimeTextFormatter.ForReadout(TimelineTimeFormat.BarsBeats));

            Assert.AreEqual(TimelineTimeFormat.Frames,
                TimeTextFormatter.ForReadout(TimelineTimeFormat.Frames));
            Assert.AreEqual(TimelineTimeFormat.Timecode,
                TimeTextFormatter.ForReadout(TimelineTimeFormat.Timecode));
        }

        // ==================== The delegated legacy shape ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToTimeText_KeepsItsOwnSeparatorAndWidth()
        {
            // The inspector's frame captions read this shape; it must not follow the ruler's.
            Assert.AreEqual("00:03.05", FrameUtils.ToTimeText(FrameRules.MinFrame + 95, 30));
            Assert.AreEqual("00:00.00", FrameUtils.ToTimeText(FrameRules.MinFrame, 30));
            Assert.AreEqual("01:01.00", FrameUtils.ToTimeText(FrameRules.MinFrame + 1830, 30));
        }
    }
}
