using System;
using System.Text.RegularExpressions;
using BH.Shared.Utils;
using NUnit.Framework;
using BH.SDK.Rules;
using UnityEngine;
using UnityEngine.TestTools;

namespace BH.Shared.Tests
{
    public class FrameUtilsTests
    {
        private const float Epsilon = 1e-4f;

        // AN OUT-OF-RANGE ARGUMENT IS REPORTED, NOT THROWN, and these three are what that report
        // looks like from a test. FrameUtils feeds Burst jobs, where a throw takes down every other
        // object scheduled in the same batch and, in a Burst player build, the process - so it
        // asserts and clamps instead (its own header carries the full reasoning). LogAssert.Expect
        // is therefore part of the assertion here: without it the logged failure fails the test.
        private static readonly Regex FrameMessage = new("Frame must be at least");
        private static readonly Regex TimeMessage = new("Time can't be negative");
        private static readonly Regex FramerateMessage = new("Framerate must be greater than 0");

        // WHETHER AN ASSERTION LOGS OR THROWS IS GLOBAL EDITOR STATE, and this fixture measures the
        // logging half, since that is what the game and the editor run with: a failed assertion is a
        // reported line and execution carries on with the clamped value. Pinning the flag rather than
        // trusting its default keeps the fixture independent of whatever else in the domain has set
        // it, and the previous value goes back so nothing else inherits this one.
        //
        // THE FLAG IS OBSOLETE (CS0618) AND STILL LOAD-BEARING. Removing it to silence the warning
        // failed the six *_ReportsAndClamps cases below: the runner's default throws, so the
        // clamped value is never returned and the expected log never arrives. The day Unity drops
        // the field, those cases stop being expressible as written and have to become
        // Assert.Throws<AssertionException> - which pins that it reports, and no longer that it
        // clamps.
#pragma warning disable CS0618
        private bool _raiseExceptions;

        [SetUp]
        public void LogAssertionsInsteadOfThrowing()
        {
            _raiseExceptions = UnityEngine.Assertions.Assert.raiseExceptions;
            UnityEngine.Assertions.Assert.raiseExceptions = false;
        }

        [TearDown]
        public void RestoreAssertionBehaviour()
        {
            UnityEngine.Assertions.Assert.raiseExceptions = _raiseExceptions;
        }
#pragma warning restore CS0618

        // ==================== ToTime / ToFrame ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToTime_ConvertsFrameToSeconds()
        {
            // A frame's time is measured from the timeline's first frame, so 30 frames LATER than
            // it is one second in.
            Assert.AreEqual(1f, FrameUtils.ToTime(FrameRules.MinFrame + 30, 30), Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToTime_FirstFrame_ReturnsZero()
        {
            Assert.AreEqual(0f, FrameUtils.ToTime(FrameRules.MinFrame, 30), Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToTime_FrameBelowTheFirstOne_ReportsAndClamps()
        {
            LogAssert.Expect(LogType.Assert, FrameMessage);
            Assert.AreEqual(0f, FrameUtils.ToTime(-1, 30), Epsilon);

            LogAssert.Expect(LogType.Assert, FrameMessage);
            Assert.AreEqual(0f, FrameUtils.ToTime(FrameRules.NoFrame, 30), Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToTime_ZeroFramerate_ReportsAndClamps()
        {
            LogAssert.Expect(LogType.Assert, FramerateMessage);
            Assert.AreEqual((10 - FrameRules.MinFrame) / (float)FrameRules.MinFramerate,
                FrameUtils.ToTime(10, 0), Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToFrame_UsesFloor_NotRound()
        {
            // 30.99 frames worth of time should floor to 30 elapsed frames, not round up to 31.
            Assert.AreEqual(FrameRules.MinFrame + 30, FrameUtils.ToFrame(1.033f, 30));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToFrame_ZeroTime_ReturnsTheFirstFrame()
        {
            Assert.AreEqual(FrameRules.MinFrame, FrameUtils.ToFrame(0f, 30));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToFrame_NegativeTime_ReportsAndClamps()
        {
            LogAssert.Expect(LogType.Assert, TimeMessage);
            Assert.AreEqual(FrameRules.MinFrame, FrameUtils.ToFrame(-0.1f, 30));
        }

        // ==================== Clamp helpers ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ClampFrame_BelowTheFirstFrame_ClampsToIt()
        {
            Assert.AreEqual(FrameRules.MinFrame, FrameUtils.ClampFrame(-5));
            Assert.AreEqual(FrameRules.MinFrame, FrameUtils.ClampFrame(FrameRules.NoFrame));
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
        public void ToLocalTime_NegativeStartTime_ReportsAndClamps()
        {
            // The start clamps to the beginning of the level, so what is left is the whole of the
            // time passed in - wrong, but bounded, which is the point.
            LogAssert.Expect(LogType.Assert, TimeMessage);
            Assert.AreEqual(5f, FrameUtils.ToLocalTime(5f, -1f), Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToLocalFrame_CountsFromTheSpansOwnFirstFrame()
        {
            // Seven frames after the start, and a local frame is a frame - so the span's own first
            // frame is local MinFrame and this one is seven past it.
            Assert.AreEqual(FrameRules.MinFrame + 7, FrameUtils.ToLocalFrame(10, 3));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToLocalFrame_StartFrameAfterFrame_NegativeResult_ReportsAndClamps()
        {
            // frame - startFrame is negative, which is still a defect - reported, then clamped onto
            // the span's own first frame. ToLocalFrameClamped is the twin that does it in silence,
            // for the callers where the same value is legal (an anchored start).
            LogAssert.Expect(LogType.Assert, FrameMessage);
            Assert.AreEqual(FrameRules.MinFrame, FrameUtils.ToLocalFrame(3, 10));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToLocalFrameClamped_StartFrameAfterFrame_ReturnsFirstFrame()
        {
            // What the render path asks for: an anchored start makes this case legal data, so the
            // lead-in resolves to the object's own first frame rather than throwing.
            Assert.AreEqual(FrameRules.MinFrame, FrameUtils.ToLocalFrameClamped(3, 10));
            Assert.AreEqual(FrameRules.MinFrame, FrameUtils.ToLocalFrameClamped(FrameRules.MinFrame, 19));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToLocalFrameClamped_InsideTheSpan_MatchesToLocalFrame()
        {
            // Clamping may only affect the lead-in; everything at or after the start must stay
            // bit-for-bit what the unclamped twin answers.
            Assert.AreEqual(FrameUtils.ToLocalFrame(10, 3), FrameUtils.ToLocalFrameClamped(10, 3));
            Assert.AreEqual(FrameUtils.ToLocalFrame(10, 10), FrameUtils.ToLocalFrameClamped(10, 10));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToGlobalFrame_IsTheInverseOfToLocalFrame()
        {
            Assert.AreEqual(10, FrameUtils.ToGlobalFrame(FrameRules.MinFrame, 10));
            Assert.AreEqual(12, FrameUtils.ToGlobalFrame(3, 10));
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
        public void LerpFrame_FirstFrame_DoesNotThrow()
        {
            // Regression: LerpFrame used to assert via AssertFramerate (requires > 0), which
            // rejected the timeline's own first frame - the one value it is most likely to be
            // handed.
            Assert.DoesNotThrow(() => FrameUtils.LerpFrame(FrameRules.MinFrame, 11, 0.5f));
            Assert.AreEqual(6, FrameUtils.LerpFrame(FrameRules.MinFrame, 11, 0.5f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void LerpFrame_EndOnTheFirstFrame_DoesNotThrow()
        {
            Assert.DoesNotThrow(() => FrameUtils.LerpFrame(10, FrameRules.MinFrame, 0.5f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void LerpFrame_NegativeStartFrame_StillReports()
        {
            // A genuinely negative frame is still rejected - it just reports instead of throwing,
            // and lerps from the clamped start.
            LogAssert.Expect(LogType.Assert, FrameMessage);
            Assert.AreEqual(5, FrameUtils.LerpFrame(-1, 10, 0.5f));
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
            // 95 frames elapsed @ 30fps = 3s and five frames past that second's start. The frame
            // field measures that distance, so it counts from zero - it is not a frame number.
            Assert.AreEqual("00:03.05", FrameUtils.ToTimeText(FrameRules.MinFrame + 95, 30));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToTimeText_FirstFrame_FormatsAllZeroes()
        {
            // Nothing has elapsed on the timeline's first frame, and every field of a timecode
            // measures elapsed distance - so all three of them read zero.
            Assert.AreEqual("00:00.00", FrameUtils.ToTimeText(FrameRules.MinFrame, 30));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToTimeText_MinutesRollOver()
        {
            // 61 seconds worth of frames @ 30fps = 1830 elapsed frames -> 01:01.00
            Assert.AreEqual("01:01.00", FrameUtils.ToTimeText(FrameRules.MinFrame + 1830, 30));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToTimeText_HighFramerate_UsesMoreFrameDigits()
        {
            // framerate=1000 -> frameDigits=3, since the field's largest value is 999
            Assert.AreEqual("00:00.005", FrameUtils.ToTimeText(FrameRules.MinFrame + 5, 1000));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToTimeText_FrameBelowTheFirstOne_Throws()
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