using BH.SDK.Models.Enums.Settings;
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
        // ==================== Frames ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Format_Frames_IsTheBareIndex()
        {
            Assert.AreEqual("1275", TimeTextFormatter.Format(1275, 60, TimelineTimeFormat.Frames, 15));
            Assert.AreEqual("0", TimeTextFormatter.Format(0, 60, TimelineTimeFormat.Frames, 1));
        }

        // ==================== Timecode ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Format_Timecode_IsMinutesAndSeconds()
        {
            Assert.AreEqual("0:21", TimeTextFormatter.Format(1275, 60, TimelineTimeFormat.Timecode, 60));
            Assert.AreEqual("1:00", TimeTextFormatter.Format(3600, 60, TimelineTimeFormat.Timecode, 60));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Format_Timecode_GrowsHoursOnlyWhenTheLevelReachesThem()
        {
            // 1:04:21 at 60 fps
            const int frame = (3600 + 4 * 60 + 21) * 60;
            Assert.AreEqual("1:04:21", TimeTextFormatter.Format(frame, 60, TimelineTimeFormat.Timecode, 60));
            Assert.AreEqual("59:59", TimeTextFormatter.Format(3599 * 60, 60, TimelineTimeFormat.Timecode, 60));
        }

        // ==================== Auto-precision ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Format_TimecodeFrames_PrintsTheFrameFieldOnlyBelowASecondOfStep()
        {
            Assert.AreEqual("0:21:15", TimeTextFormatter.Format(1275, 60, TimelineTimeFormat.TimecodeFrames, 15));

            // At a whole second of step the frame field is ":00" on every label and carries nothing.
            Assert.AreEqual("0:21", TimeTextFormatter.Format(1275, 60, TimelineTimeFormat.TimecodeFrames, 60));
            Assert.AreEqual("0:21", TimeTextFormatter.Format(1275, 60, TimelineTimeFormat.TimecodeFrames, 900));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Format_BarsBeats_FallsBackToTimecode()
        {
            Assert.AreEqual("0:21", TimeTextFormatter.Format(1275, 60, TimelineTimeFormat.BarsBeats, 60));
        }

        // ==================== Width ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Format_FixedWidth_PadsTheLeadingField()
        {
            Assert.AreEqual("00:21:15",
                TimeTextFormatter.Format(1275, 60, TimelineTimeFormat.TimecodeFrames, 1, fixedWidth: true));
            Assert.AreEqual("0:21:15",
                TimeTextFormatter.Format(1275, 60, TimelineTimeFormat.TimecodeFrames, 1));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FrameDigits_FollowTheFramerate()
        {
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
                TimeTextFormatter.Format(5, 1000, TimelineTimeFormat.TimecodeFrames, 1));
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
            Assert.AreEqual("00:03.05", FrameUtils.ToTimeText(95, 30));
            Assert.AreEqual("00:00.00", FrameUtils.ToTimeText(0, 30));
            Assert.AreEqual("01:01.00", FrameUtils.ToTimeText(1830, 30));
        }
    }
}
