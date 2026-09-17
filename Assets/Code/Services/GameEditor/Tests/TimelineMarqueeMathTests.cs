using System.Collections.Generic;
using BH.Services.GameEditor.Timelines.Utils;
using BH.Shared.Collections;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Tests
{
    // THE BOX IS A SET OF GRID CELLS, not a pixel rectangle, and every test here is about one of the
    // two crossings that follows from it: pixels into cells (TryResolve) and cells back into pixels
    // (ToContentRect). "The drawn edges land on whole frames and whole lanes" is not checked
    // anywhere in the view - it is the round-trip below, and it holds by construction or not at all.
    [TestFixture]
    public class TimelineMarqueeMathTests
    {
        // A timeline whose numbers are all distinct, so a formula reading the wrong one shows up.
        private const float FrameWidth = 10f;
        private const float LaneHeight = 20f;
        private const int ContentOffset = 4; // StartPadFrames 5 minus FrameRules.MinFrame
        private const int MinLane = 0;
        private const int MaxLane = 10; // exclusive - last real lane is 9
        private const int FirstFrame = 1;
        private const int LastFrame = 100;

        private static bool Resolve(float2 a, float2 b, out TimelineMarqueeMath.MarqueeRect rect)
            => TimelineMarqueeMath.TryResolve(a, b, FrameWidth, LaneHeight, ContentOffset,
                MinLane, MaxLane, FirstFrame, LastFrame, out rect);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryResolve_QuantizesToWholeCells()
        {
            // x 75 sits inside frame 3's cell ((3 + 4) * 10 = 70), x 117 inside frame 7's.
            Assert.IsTrue(Resolve(new float2(75f, 5f), new float2(117f, 45f), out var rect));

            Assert.AreEqual(3, rect.FrameMin);
            Assert.AreEqual(7, rect.FrameMax);
            Assert.AreEqual(0, rect.LaneMin);
            Assert.AreEqual(2, rect.LaneMax);
            Assert.AreEqual(5, rect.FrameCount);
            Assert.AreEqual(3, rect.LaneCount);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryResolve_IsSymmetric()
        {
            var a = new float2(75f, 5f);
            var b = new float2(117f, 45f);

            Assert.IsTrue(Resolve(a, b, out var forward));
            Assert.IsTrue(Resolve(b, a, out var backward));

            Assert.AreEqual(forward.FrameMin, backward.FrameMin);
            Assert.AreEqual(forward.FrameMax, backward.FrameMax);
            Assert.AreEqual(forward.LaneMin, backward.LaneMin);
            Assert.AreEqual(forward.LaneMax, backward.LaneMax);
        }

        // A press that never moves still resolves - it is the degenerate box, not a failure, and the
        // view falls back to its ordinary click path for it rather than this.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryResolve_ZeroTravel_CoversExactlyOneCell()
        {
            var point = new float2(73f, 7f);

            Assert.IsTrue(Resolve(point, point, out var rect));

            Assert.AreEqual(1, rect.FrameCount);
            Assert.AreEqual(1, rect.LaneCount);
            Assert.AreEqual(3, rect.FrameMin);
            Assert.AreEqual(0, rect.LaneMin);
        }

        // floor, not an (int) cast: a drag that left the content upwards produces a negative index,
        // and a cast towards zero would report the first lane as covered when the pointer was above
        // it the whole time.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryResolve_EntirelyAboveTheFirstLane_Refuses()
        {
            Assert.IsFalse(Resolve(new float2(75f, -5f), new float2(117f, -1f), out _));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryResolve_EntirelyBeforeTheFirstFrame_Refuses()
        {
            Assert.IsFalse(Resolve(new float2(-25f, 5f), new float2(-5f, 45f), out _));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryResolve_ClampsToWhatTheTimelineHolds()
        {
            // Far past the last frame and past the last lane on both axes.
            Assert.IsTrue(Resolve(new float2(75f, 5f), new float2(5000f, 900f), out var rect));

            Assert.AreEqual(3, rect.FrameMin);
            Assert.AreEqual(LastFrame, rect.FrameMax);
            Assert.AreEqual(MinLane, rect.LaneMin);
            Assert.AreEqual(MaxLane - 1, rect.LaneMax, "MaxLane is exclusive");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryResolve_NegativeLanes_AreRepresentable()
        {
            // Level lanes ARE effective layers, which go negative - the clamp must not assume zero.
            Assert.IsTrue(TimelineMarqueeMath.TryResolve(new float2(75f, 5f), new float2(117f, 45f),
                FrameWidth, LaneHeight, ContentOffset, -8, 4, FirstFrame, LastFrame, out var rect));

            Assert.AreEqual(-8, rect.LaneMin);
            Assert.AreEqual(-6, rect.LaneMax);
        }

        // THIS IS THE "EDGES LAND ON THE GRID" REQUIREMENT, stated as the only thing that can hold
        // it: the drawn rectangle resolves back to the very cells it was built from.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ToContentRect_IsTheInverseOfTryResolve()
        {
            var source = new TimelineMarqueeMath.MarqueeRect(3, 7, 1, 4);

            var drawn = TimelineMarqueeMath.ToContentRect(source, FrameWidth, LaneHeight,
                ContentOffset, MinLane);

            Assert.AreEqual((3 + ContentOffset) * FrameWidth, drawn.x, 1e-3f);
            Assert.AreEqual(1 * LaneHeight, drawn.y, 1e-3f);
            Assert.AreEqual(5 * FrameWidth, drawn.width, 1e-3f);
            Assert.AreEqual(4 * LaneHeight, drawn.height, 1e-3f);

            // Sampled just inside the far corner, which is where the box ENDS - xMax itself is the
            // leading edge of the next cell, exactly as the playhead's boundary is not a frame.
            Assert.IsTrue(Resolve(new float2(drawn.xMin, drawn.yMin),
                new float2(drawn.xMax - 0.01f, drawn.yMax - 0.01f), out var round));

            Assert.AreEqual(source.FrameMin, round.FrameMin);
            Assert.AreEqual(source.FrameMax, round.FrameMax);
            Assert.AreEqual(source.LaneMin, round.LaneMin);
            Assert.AreEqual(source.LaneMax, round.LaneMax);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToQueryViewport_CoversTheLastCellAndStopsThere()
        {
            var viewport = TimelineMarqueeMath.ToQueryViewport(
                new TimelineMarqueeMath.MarqueeRect(3, 7, 2, 5));

            Assert.AreEqual(3f, viewport.StartX, 0.01f);
            Assert.AreEqual(8f, viewport.EndX, 0.01f, "the trailing edge of cell 7");
            Assert.AreEqual(2, viewport.StartY);
            Assert.AreEqual(5, viewport.EndY - 1, "Query treats EndY as exclusive");
        }

        // The two boundary cases the epsilon exists for, measured against the real tree rather than
        // restated: a clip ending exactly where the box begins is OUTSIDE it, and a clip starting
        // exactly where the box ends is outside it too - while a point item, stored half a frame
        // either side of its own frame, is caught by the half of it that is inside.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ToQueryViewport_AgainstTheTree_KeepsTheHalfOpenBoundaries()
        {
            using var tree = new TimelineSegmentTree(Allocator.Persistent);
            using var results = new NativeList<int>(8, Allocator.Persistent);

            const int endsAtBoxStart = 1;
            const int startsAtBoxEnd = 2;
            const int insideTheBox = 3;
            const int pointOnBoxEnd = 4;

            // The box below is frames 10..20 on lane 0.
            tree.Add(new TimelineItem(endsAtBoxStart, 5f, 5f, 0)); // [5, 10)
            tree.Add(new TimelineItem(startsAtBoxEnd, 21f, 5f, 0)); // [21, 26)
            tree.Add(new TimelineItem(insideTheBox, 12f, 3f, 0)); // [12, 15)
            tree.Add(new TimelineItem(pointOnBoxEnd, 20.5f, 1f, 0)); // a point drawn on frame 21

            tree.Query(TimelineMarqueeMath.ToQueryViewport(
                new TimelineMarqueeMath.MarqueeRect(10, 20, 0, 0)), results);

            var caught = new List<int>(results.Length);
            for (var i = 0; i < results.Length; i++) caught.Add(results[i]);

            CollectionAssert.Contains(caught, insideTheBox);
            CollectionAssert.Contains(caught, pointOnBoxEnd);
            CollectionAssert.DoesNotContain(caught, endsAtBoxStart);
            CollectionAssert.DoesNotContain(caught, startsAtBoxEnd);
        }

        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        [TestCase(true, true, TimelineMarqueeMath.MarqueeTarget.Keys)]
        [TestCase(true, false, TimelineMarqueeMath.MarqueeTarget.Keys)]
        [TestCase(false, true, TimelineMarqueeMath.MarqueeTarget.Beats)]
        [TestCase(false, false, TimelineMarqueeMath.MarqueeTarget.None)]
        public void ResolveMixedTarget_PicksOne(bool anyKeys, bool anyBeats,
            TimelineMarqueeMath.MarqueeTarget expected)
        {
            Assert.AreEqual(expected, TimelineMarqueeMath.ResolveMixedTarget(anyKeys, anyBeats));
        }
    }
}
