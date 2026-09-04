using BH.SDK.Rules;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared.Utils;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    // What these pin is that the rate is a function of the LEVEL and of nothing else. The
    // sensitivity this replaced was Unity's own, a function of the NUMBER being dragged, so the
    // playhead stepped two frames at a time past frame 1111 and three past 4444 - the coarseness of
    // the tool depended on where in the level the author was standing. It is one rung everywhere
    // now, and that rung is four points to a frame.

    public class FrameScrubMathTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FramesPerPoint_ScalesWithTheFramerate_SoADragCoversTheSameSecond()
        {
            // Half the framerate, half the frames per point - the same stroke, the same second.
            Assert.AreEqual(0.125f, FrameScrubMath.FramesPerPoint(30), 1e-5f);
            Assert.AreEqual(0.1f, FrameScrubMath.FramesPerPoint(24), 1e-5f);
        }

        // THE RUNG ITSELF: four points of drag to one frame, which is what puts a frame under a
        // hand - see FrameScrubMath's header for why a panel point is not a screen pixel.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FramesPerPoint_AtSixtyFps_IsOneFramePerFourPoints()
        {
            Assert.AreEqual(0.25f, FrameScrubMath.FramesPerPoint(60), 1e-5f);
        }

        // The ratio of the two constants is what fixes where the cap starts binding, and 60 is the
        // framerate every trade in FrameScrubMath's header is stated against. Moving one constant
        // without the other moves that line silently.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FramesPerPoint_StartsBindingAtSixtyFps()
        {
            Assert.AreEqual(FrameScrubMath.MaxFramesPerPoint, FrameScrubMath.FramesPerPoint(60), 1e-5f);
            Assert.Less(FrameScrubMath.FramesPerPoint(59), FrameScrubMath.MaxFramesPerPoint);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FramesPerPoint_NeverExceedsTheCap()
        {
            for (var framerate = FrameRules.MinFramerate; framerate <= FrameRules.MaxFramerate; framerate++)
                Assert.LessOrEqual(FrameScrubMath.FramesPerPoint(framerate), FrameScrubMath.MaxFramesPerPoint,
                    $"framerate {framerate}");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FramesPerPoint_WithNoUsableFramerate_FallsBackToTheCap()
        {
            Assert.AreEqual(FrameScrubMath.MaxFramesPerPoint, FrameScrubMath.FramesPerPoint(0), 1e-5f);
            Assert.AreEqual(FrameScrubMath.MaxFramesPerPoint, FrameScrubMath.FramesPerPoint(-30), 1e-5f);
        }

        // COARSE TRAVEL, and it is a modifier rather than a second rate because the base rung is
        // deliberately the slow one. Nothing in FrameScrubMath knows about acceleration -
        // FrameLabelField multiplies the delta by it before asking - so this is a cross-file
        // contract and the only place it is written down.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheCoarseModifier_RestoresOneFramePerPoint()
        {
            var coarse = UIUtils.Acceleration(shiftPressed: true, altPressed: false);

            Assert.AreEqual(1f, FrameScrubMath.FramesPerPoint(60) * coarse, 1e-5f);
        }

        // The whole mechanism at this rate rather than an edge case: every single move of a drag is
        // worth a quarter of a frame, so rounded per move a stroke would move nothing at all.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Step_CarriesTheRemainder_SoAPointAtATimeStillLandsOnAFrame()
        {
            var rate = FrameScrubMath.FramesPerPoint(60);
            var remainder = 0f;

            Assert.AreEqual(0, FrameScrubMath.Step(1f, rate, ref remainder));
            Assert.AreEqual(0, FrameScrubMath.Step(1f, rate, ref remainder));
            Assert.AreEqual(0, FrameScrubMath.Step(1f, rate, ref remainder));
            Assert.AreEqual(1, FrameScrubMath.Step(1f, rate, ref remainder));
            Assert.AreEqual(0, FrameScrubMath.Step(1f, rate, ref remainder));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Step_CarriesBackwardsToo()
        {
            var rate = FrameScrubMath.FramesPerPoint(60);
            var remainder = 0f;

            Assert.AreEqual(0, FrameScrubMath.Step(-1f, rate, ref remainder));
            Assert.AreEqual(0, FrameScrubMath.Step(-1f, rate, ref remainder));
            Assert.AreEqual(0, FrameScrubMath.Step(-1f, rate, ref remainder));
            Assert.AreEqual(-1, FrameScrubMath.Step(-1f, rate, ref remainder));
        }

        // A stroke of N points must move exactly what N points are worth, however it was chopped up
        // into moves - which is the whole reason the fraction is truncated and carried rather than
        // rounded per move.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Step_OverAWholeStroke_MovesWhatTheStrokeIsWorth()
        {
            var rate = FrameScrubMath.FramesPerPoint(24); // 0.1 - ten points to a frame
            var remainder = 0f;
            var total = 0;

            for (var move = 0; move < 100; move++)
                total += FrameScrubMath.Step(1f, rate, ref remainder);

            Assert.AreEqual(10, total);
        }

        // A second of level is one drag distance, and it is the SAME distance whatever the level's
        // framerate - the whole point of expressing the rate as a time.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Step_OverPointsPerSecond_MovesOneSecondOfLevel()
        {
            foreach (var framerate in new[] { 24, 30, 60 })
            {
                var rate = FrameScrubMath.FramesPerPoint(framerate);
                var remainder = 0f;
                var total = 0;

                for (var point = 0; point < (int)FrameScrubMath.PointsPerSecond; point++)
                    total += FrameScrubMath.Step(1f, rate, ref remainder);

                Assert.AreEqual(framerate, total, $"framerate {framerate}");
            }
        }

        // NiceDelta multiplies a magnitude by an acceleration, so a degenerate pointer delta reaches
        // here rather than being caught upstream. Moving nothing is the only safe answer, and the
        // carry has to go with it or the next real move fires whatever was left in it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Step_OnANonFiniteDelta_MovesNothingAndClearsTheCarry()
        {
            var remainder = 0.75f;

            Assert.AreEqual(0, FrameScrubMath.Step(float.NaN, 1f, ref remainder));
            Assert.AreEqual(0f, remainder);

            remainder = 0.75f;
            Assert.AreEqual(0, FrameScrubMath.Step(float.PositiveInfinity, 1f, ref remainder));
            Assert.AreEqual(0f, remainder);
        }

        // One point of drag can never move more than one frame at any framerate the format allows -
        // the property the old value-derived sensitivity broke, since past frame 1111 a single point
        // was worth whatever the square root of the playhead happened to be.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Step_NeverMovesMoreThanOneFramePerPoint_AtAnyLegalFramerate()
        {
            for (var framerate = FrameRules.MinFramerate; framerate <= FrameRules.MaxFramerate; framerate++)
            {
                var framesPerPoint = FrameScrubMath.FramesPerPoint(framerate);
                var remainder = 0f;

                for (var move = 0; move < 32; move++)
                {
                    var frames = FrameScrubMath.Step(1f, framesPerPoint, ref remainder);
                    Assert.LessOrEqual(frames, 1, $"framerate {framerate}, move {move}");
                }
            }
        }
    }
}