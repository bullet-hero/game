using System;
using BH.Shared.Utils;
using NUnit.Framework;

namespace BH.Shared.Tests
{
    public class FrameUtilsTests
    {
        private const float Epsilon = 1e-4f;

        // ==================== ToTime / ToFrame ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToTime_ConvertsFrameToSeconds()
        {
            Assert.AreEqual(1f, FrameUtils.ToTime(30, 30), Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToTime_ZeroFrame_ReturnsZero()
        {
            Assert.AreEqual(0f, FrameUtils.ToTime(0, 30), Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToTime_NegativeFrame_Throws()
        {
            Assert.Throws<Exception>(() => FrameUtils.ToTime(-1, 30));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToTime_ZeroFramerate_Throws()
        {
            Assert.Throws<Exception>(() => FrameUtils.ToTime(10, 0));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToFrame_UsesFloor_NotRound()
        {
            // 30.99 frames worth of time should floor to 30, not round up to 31.
            Assert.AreEqual(30, FrameUtils.ToFrame(1.033f, 30));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToFrame_ZeroTime_ReturnsZero()
        {
            Assert.AreEqual(0, FrameUtils.ToFrame(0f, 30));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToFrame_NegativeTime_Throws()
        {
            Assert.Throws<Exception>(() => FrameUtils.ToFrame(-0.1f, 30));
        }

        // ==================== Clamp helpers ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ClampFrame_NegativeFrame_ClampsToZero()
        {
            Assert.AreEqual(0, FrameUtils.ClampFrame(-5));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ClampFrame_PositiveFrame_StaysUnchanged()
        {
            Assert.AreEqual(42, FrameUtils.ClampFrame(42));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ClampTime_NegativeTime_ClampsToZero()
        {
            Assert.AreEqual(0f, FrameUtils.ClampTime(-1.5f), Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ClampFramerate_BelowMin_ClampsToOne()
        {
            Assert.AreEqual(1, FrameUtils.ClampFramerate(0));
            Assert.AreEqual(1, FrameUtils.ClampFramerate(-10));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ClampFramerate_HasNoUpperBound()
        {
            Assert.AreEqual(1_000_000, FrameUtils.ClampFramerate(1_000_000));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ClampSpeed_ClampsToMinAndMax()
        {
            Assert.AreEqual(-2f, FrameUtils.ClampSpeed(-10f), Epsilon);
            Assert.AreEqual(2f, FrameUtils.ClampSpeed(10f), Epsilon);
            Assert.AreEqual(1.5f, FrameUtils.ClampSpeed(1.5f), Epsilon);
        }

        // ==================== FormatSpeed ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FormatSpeed_RoundsToNearestSpeedStep()
        {
            Assert.AreEqual(1.2f, FrameUtils.FormatSpeed(1.23f), Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FormatSpeed_AboveMax_ClampsAfterRounding()
        {
            Assert.AreEqual(2f, FrameUtils.FormatSpeed(5f), Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FormatSpeed_BelowMin_ClampsAfterRounding()
        {
            Assert.AreEqual(-2f, FrameUtils.FormatSpeed(-5f), Epsilon);
        }

        // ==================== Local/Global frame & time ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToLocalTime_SubtractsStartTime()
        {
            Assert.AreEqual(2f, FrameUtils.ToLocalTime(5f, 3f), Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToLocalTime_NegativeStartTime_Throws()
        {
            Assert.Throws<Exception>(() => FrameUtils.ToLocalTime(5f, -1f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToLocalFrame_SubtractsStartFrame()
        {
            Assert.AreEqual(7, FrameUtils.ToLocalFrame(10, 3));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToLocalFrame_StartFrameAfterFrame_NegativeResult_Throws()
        {
            // frame - startFrame would be negative, which AssertFrame rejects.
            Assert.Throws<Exception>(() => FrameUtils.ToLocalFrame(3, 10));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToGlobalFrame_AddsStartFrame()
        {
            Assert.AreEqual(13, FrameUtils.ToGlobalFrame(3, 10));
        }

        // ==================== LerpFrame / LerpTime ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void LerpFrame_Halfway_FloorsInterpolatedFrame()
        {
            Assert.AreEqual(15, FrameUtils.LerpFrame(10, 20, 0.5f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void LerpFrame_StartFrameZero_DoesNotThrow()
        {
            // Regression: LerpFrame used to assert via AssertFramerate (requires > 0),
            // which incorrectly rejected the perfectly valid frame 0.
            Assert.DoesNotThrow(() => FrameUtils.LerpFrame(0, 10, 0.5f));
            Assert.AreEqual(5, FrameUtils.LerpFrame(0, 10, 0.5f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void LerpFrame_EndFrameZero_DoesNotThrow()
        {
            Assert.DoesNotThrow(() => FrameUtils.LerpFrame(10, 0, 0.5f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void LerpFrame_NegativeStartFrame_StillThrows()
        {
            // AssertFrame still rejects genuinely negative frames.
            Assert.Throws<Exception>(() => FrameUtils.LerpFrame(-1, 10, 0.5f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void LerpTime_Halfway_ReturnsExactMidpoint_NotFloored()
        {
            // Regression: LerpTime used to floor its result, collapsing any fractional-second
            // interpolation (e.g. 0.5 => 0) since time is continuous, unlike frame indices.
            Assert.AreEqual(0.5f, FrameUtils.LerpTime(0f, 1f, 0.5f), Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void LerpTime_AtTZero_ReturnsStartTime()
        {
            Assert.AreEqual(3.25f, FrameUtils.LerpTime(3.25f, 10f, 0f), Epsilon);
        }

        // ==================== ToTimeText ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToTimeText_FormatsMinutesSecondsAndFrames()
        {
            // 95 frames @ 30fps = 3s + 5 frames = 00:03.05
            Assert.AreEqual("00:03.05", FrameUtils.ToTimeText(95, 30));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToTimeText_ZeroFrame_FormatsAllZeroes()
        {
            Assert.AreEqual("00:00.00", FrameUtils.ToTimeText(0, 30));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToTimeText_MinutesRollOver()
        {
            // 61 seconds worth of frames @ 30fps = 1830 frames -> 01:01.00
            Assert.AreEqual("01:01.00", FrameUtils.ToTimeText(1830, 30));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToTimeText_HighFramerate_UsesMoreFrameDigits()
        {
            // framerate=1000 -> frameDigits=3 (since framerate-1=999 < 1000)
            Assert.AreEqual("00:00.005", FrameUtils.ToTimeText(5, 1000));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToTimeText_NegativeFrame_Throws()
        {
            Assert.Throws<Exception>(() => FrameUtils.ToTimeText(-1, 30));
        }

        // ==================== ToSpeedText ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToSpeedText_PositiveSpeed_PrefixesWithSpace()
        {
            Assert.AreEqual(" 1.2", FrameUtils.ToSpeedText(1.2f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToSpeedText_NegativeSpeed_PrefixesWithMinus()
        {
            Assert.AreEqual("-2.3", FrameUtils.ToSpeedText(-2.3f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToSpeedText_Zero_PrefixesWithSpace()
        {
            Assert.AreEqual(" 0.0", FrameUtils.ToSpeedText(0f));
        }
    }
}
