using BH.SDK.Models.Enums.Settings;
using BH.Services.GameEditor.Timelines.Drawers;
using BH.Services.GameEditor.Timelines.Utils;
using NUnit.Framework;
using UnityEngine;
using BH.SDK.Rules;

namespace BH.Services.GameEditor.Tests
{
    /// <summary>
    /// The ruler's two ladders. The invariant worth the whole fixture is the last one: the line step
    /// DIVIDES the label step, which is what makes "every label sits on a line" true by construction
    /// rather than by the two ladders happening to agree.
    /// </summary>
    public class TimelineRulerMathTests
    {
        // ==================== The frame ladder (unchanged behaviour) ====================

        // Frames are given as OFFSETS from the timeline's first frame - F puts one on the
        // timeline - so these read as distances rather than as raw frame numbers.
        private static int F(int offset) => FrameRules.MinFrame + offset;

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SelectStep_IsTheOneTwoFiveLadder()
        {
            Assert.AreEqual(1, TimelineRulerMath.SelectStep(0.5f));
            Assert.AreEqual(2, TimelineRulerMath.SelectStep(1.5f));
            Assert.AreEqual(5, TimelineRulerMath.SelectStep(3f));
            Assert.AreEqual(10, TimelineRulerMath.SelectStep(6f));
            Assert.AreEqual(500, TimelineRulerMath.SelectStep(201f));
        }

        // ==================== The time ladder ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SelectTimeStep_BelowASecond_IsADivisorOfTheFramerate()
        {
            // Every one of these lands the labels on a round fraction of a second and returns the
            // frame field to :00 on the second.
            Assert.AreEqual(1, TimelineRulerMath.SelectTimeStep(1f, 60));
            Assert.AreEqual(3, TimelineRulerMath.SelectTimeStep(2.5f, 60));
            Assert.AreEqual(5, TimelineRulerMath.SelectTimeStep(5f, 60));
            Assert.AreEqual(15, TimelineRulerMath.SelectTimeStep(13f, 60));
            Assert.AreEqual(30, TimelineRulerMath.SelectTimeStep(21f, 60));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SelectTimeStep_AtOrAboveASecond_IsWholeSeconds()
        {
            Assert.AreEqual(60, TimelineRulerMath.SelectTimeStep(60f, 60));
            Assert.AreEqual(120, TimelineRulerMath.SelectTimeStep(61f, 60));
            Assert.AreEqual(900, TimelineRulerMath.SelectTimeStep(700f, 60));   // 15 s
            Assert.AreEqual(3600, TimelineRulerMath.SelectTimeStep(2000f, 60)); // 1 min
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SelectTimeStep_CompositeFramerateWithNoDivisorLeft_TakesAWholeSecond()
        {
            // 60's largest proper divisor is 30, so anything past it is a whole second - taking the
            // 1/2/5 ladder here would spell 50-frame labels drifting across the second boundary.
            Assert.AreEqual(60, TimelineRulerMath.SelectTimeStep(31f, 60));
            Assert.AreEqual(60, TimelineRulerMath.SelectTimeStep(59f, 60));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SelectTimeStep_PrimeFramerate_FallsBackToTheLadder()
        {
            // 61 has no proper divisor at all, so a whole second would be its ONLY sub-second answer.
            Assert.IsFalse(TimelineRulerMath.HasProperDivisor(61));
            Assert.AreEqual(5, TimelineRulerMath.SelectTimeStep(5f, 61));
            Assert.AreEqual(61, TimelineRulerMath.SelectTimeStep(55f, 61));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SelectTimeStep_OtherFramerates_StayOnTheirOwnDivisors()
        {
            Assert.AreEqual(4, TimelineRulerMath.SelectTimeStep(4f, 24));
            Assert.AreEqual(12, TimelineRulerMath.SelectTimeStep(9f, 24));
            Assert.AreEqual(24, TimelineRulerMath.SelectTimeStep(13f, 24));

            Assert.AreEqual(5, TimelineRulerMath.SelectTimeStep(5f, 25));
            Assert.AreEqual(25, TimelineRulerMath.SelectTimeStep(6f, 25)); // 25's divisors are 1 and 5
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SelectTimeStep_IsAlwaysAWholeNumberOfFramesAndNeverBelowWhatWasAsked()
        {
            var framerates = new[] { 24, 25, 30, 50, 60, 61, 120 };
            foreach (var framerate in framerates)
            {
                for (var minFrames = 1; minFrames < framerate * 4; minFrames++)
                {
                    var step = TimelineRulerMath.SelectTimeStep(minFrames, framerate);
                    Assert.GreaterOrEqual(step, minFrames,
                        "fps " + framerate + ", asked " + minFrames);
                }
            }
        }

        // ==================== Major vs minor ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SelectMinorStep_TakesTheFinestDivisorThatStillFits()
        {
            Assert.AreEqual(10, TimelineRulerMath.SelectMinorStep(60, 10f));
            Assert.AreEqual(5, TimelineRulerMath.SelectMinorStep(15, 4f));
            Assert.AreEqual(1, TimelineRulerMath.SelectMinorStep(1, 1f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SelectMinorStep_NeverGoesBelowTheSpacingAsked()
        {
            // A major with no usable divisor keeps its own step rather than drawing lines too close.
            Assert.AreEqual(7, TimelineRulerMath.SelectMinorStep(7, 5f));
            Assert.AreEqual(60, TimelineRulerMath.SelectMinorStep(60, 45f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SelectMinorStep_AlwaysDividesTheMajorStep()
        {
            // The invariant the whole major/minor split exists for.
            var formats = new[]
            {
                TimelineTimeFormat.Frames, TimelineTimeFormat.Timecode,
                TimelineTimeFormat.TimecodeFrames, TimelineTimeFormat.BarsBeats,
            };

            foreach (var format in formats)
            foreach (var framerate in new[] { 24, 30, 60 })
            {
                for (var minLabel = 1; minLabel < 400; minLabel += 3)
                {
                    var major = TimelineRulerMath.SelectMajorStep(minLabel, format, framerate);

                    for (var minLine = 1; minLine <= minLabel; minLine += 3)
                    {
                        var minor = TimelineRulerMath.SelectMinorStep(major, minLine);
                        Assert.AreEqual(0, major % minor,
                            "major " + major + " minor " + minor);
                        Assert.LessOrEqual(minor, major);
                    }
                }
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void LinesConfig_WithNoLabelSpacing_FallsBackToTheLabelDefault()
        {
            // An asset written before the field carries 0, and taking the LINE spacing there would
            // let this drawer pick a major step of its own - which under a time format need not
            // divide the label drawer's.
            var config = new FrameLinesDrawer.Config(20f, 20f, 200f, 1f, Color.white, 32);

            Assert.AreEqual(FrameLinesDrawer.Config.DefaultLabelSpacingPx, config.LabelSpacingPx);

            config.minLabelSpacingPx = 45f;
            Assert.AreEqual(45f, config.LabelSpacingPx);
        }

        // ==================== Snapping ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SnapDown_SnapsTowardsTheFirstFrameOnBothSides()
        {
            // The grid is anchored on the timeline's own first frame, so its lines sit at
            // MinFrame, MinFrame + 5, MinFrame + 10 ... rather than at 0, 5, 10.
            Assert.AreEqual(F(10), TimelineRulerMath.SnapDown(F(14), 5));
            Assert.AreEqual(F(10), TimelineRulerMath.SnapDown(F(10), 5));

            // Inside the start pad the offset is negative and a plain `%` would snap the wrong way.
            Assert.AreEqual(F(-10), TimelineRulerMath.SnapDown(F(-6), 5));
            Assert.AreEqual(F(-5), TimelineRulerMath.SnapDown(F(-5), 5));
        }

        // The two formats count different things and therefore anchor differently: a second-
        // stepping ruler has to land on the frame a second BEGINS on, a frame-stepping one on the
        // round numbers an author says out loud.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AnchorOf_PutsFrameNumbersOnZeroAndTimesOnTheFirstFrame()
        {
            Assert.AreEqual(FrameRules.NoFrame, TimelineRulerMath.AnchorOf(TimelineTimeFormat.Frames));
            Assert.AreEqual(FrameRules.MinFrame, TimelineRulerMath.AnchorOf(TimelineTimeFormat.Timecode));
            Assert.AreEqual(FrameRules.MinFrame, TimelineRulerMath.AnchorOf(TimelineTimeFormat.TimecodeFrames));
            Assert.AreEqual(FrameRules.MinFrame, TimelineRulerMath.AnchorOf(TimelineTimeFormat.BarsBeats));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SnapDown_OnTheZeroAnchor_LandsOnRoundFrameNumbers()
        {
            var anchor = TimelineRulerMath.AnchorOf(TimelineTimeFormat.Frames);

            Assert.AreEqual(100, TimelineRulerMath.SnapDown(149, 50, anchor));
            Assert.AreEqual(150, TimelineRulerMath.SnapDown(150, 50, anchor));
            Assert.AreEqual(0, TimelineRulerMath.SnapDown(49, 50, anchor));
        }

        // Zero is not a frame, so the mark that lands on it is drawn on the first one instead -
        // the ruler reads 1, 50, 100 rather than starting at a frame nobody can reach.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void MarkFrame_LiftsEverythingBelowTheOriginOntoIt()
        {
            Assert.AreEqual(FrameRules.MinFrame, TimelineRulerMath.MarkFrame(FrameRules.NoFrame));
            Assert.AreEqual(FrameRules.MinFrame, TimelineRulerMath.MarkFrame(-50));
            Assert.AreEqual(FrameRules.MinFrame, TimelineRulerMath.MarkFrame(FrameRules.MinFrame));
            Assert.AreEqual(50, TimelineRulerMath.MarkFrame(50));
        }
    }
}
