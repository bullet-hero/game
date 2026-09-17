using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Timelines.Utils;
using NUnit.Framework;
using BH.SDK.Rules;

namespace BH.Services.GameEditor.Tests
{
    /// <summary>
    /// TimelineDragMath - where an Edges gesture grabbed a clip and what that does to its span. The
    /// case worth pinning is a clip narrower than two edge handles: the zones would meet and the
    /// body would be unreachable, so the handle shrinks with the clip instead of eating it.
    /// </summary>
    [TestFixture]
    public class TimelineDragMathTests
    {
        private const float EdgeHandlePx = 8f;

        // Frames are given as OFFSETS from the timeline's first frame - F puts one on the
        // timeline - so these read as distances rather than as raw frame numbers.
        private static int F(int offset) => FrameRules.MinFrame + offset;

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveEdge_NearEitherEnd_IsThatEdge()
        {
            Assert.AreEqual(TimelineItemEdge.Start, TimelineDragMath.ResolveEdge(2f, 100f, EdgeHandlePx));
            Assert.AreEqual(TimelineItemEdge.End, TimelineDragMath.ResolveEdge(97f, 100f, EdgeHandlePx));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveEdge_InTheBody_IsNone()
        {
            Assert.AreEqual(TimelineItemEdge.None, TimelineDragMath.ResolveEdge(50f, 100f, EdgeHandlePx));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ResolveEdge_ShortClip_StillLeavesABodyToSlip()
        {
            // 10px wide: two 8px handles would cover it twice over, so each shrinks to 4px (40%).
            Assert.AreEqual(TimelineItemEdge.Start, TimelineDragMath.ResolveEdge(1f, 10f, EdgeHandlePx));
            Assert.AreEqual(TimelineItemEdge.None, TimelineDragMath.ResolveEdge(5f, 10f, EdgeHandlePx));
            Assert.AreEqual(TimelineItemEdge.End, TimelineDragMath.ResolveEdge(9f, 10f, EdgeHandlePx));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveEdge_ZeroWidth_IsNone()
        {
            Assert.AreEqual(TimelineItemEdge.None, TimelineDragMath.ResolveEdge(0f, 0f, EdgeHandlePx));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void PixelsToFrames_RoundsToTheNearestFrame()
        {
            Assert.AreEqual(2, TimelineDragMath.PixelsToFrames(41f, 20f));
            Assert.AreEqual(-1, TimelineDragMath.PixelsToFrames(-12f, 20f));
            Assert.AreEqual(0, TimelineDragMath.PixelsToFrames(100f, 0f), "a zero-width frame converts nothing");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ResizeSpan_MovesOnlyTheDraggedEdge()
        {
            var span = new FrameSpan(10, 20);

            var start = TimelineDragMath.ResizeSpan(span, TimelineItemEdge.Start, 5);
            Assert.AreEqual(15, start.StartFrame);
            Assert.AreEqual(30, start.EndFrame);

            var end = TimelineDragMath.ResizeSpan(span, TimelineItemEdge.End, -5);
            Assert.AreEqual(10, end.StartFrame);
            Assert.AreEqual(25, end.EndFrame);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ResizeSpan_NeverCollapsesBelowOneFrame()
        {
            var span = new FrameSpan(10, 20);

            Assert.AreEqual(1, TimelineDragMath.ResizeSpan(span, TimelineItemEdge.Start, 100).FrameDuration);
            Assert.AreEqual(1, TimelineDragMath.ResizeSpan(span, TimelineItemEdge.End, -100).FrameDuration);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ResizeSpan_StartNeverGoesBelowTheFirstFrame()
        {
            var result = TimelineDragMath.ResizeSpan(new FrameSpan(5, 20), TimelineItemEdge.Start, -100);

            Assert.AreEqual(FrameRules.MinFrame, result.StartFrame);
            Assert.AreEqual(25, result.EndFrame);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ClampSlip_HoldsEveryKeyframeInsideTheSpan()
        {
            // Keys at local 3..18 of a 20-frame span (offsets 2..17 from its first frame): room for
            // +2 and for -2, no more.
            Assert.AreEqual(2, TimelineDragMath.ClampSlip(10, F(2), F(17), 20));
            Assert.AreEqual(-2, TimelineDragMath.ClampSlip(-10, F(2), F(17), 20));
            Assert.AreEqual(1, TimelineDragMath.ClampSlip(1, F(2), F(17), 20));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ClampSlip_NoKeyframes_ConstrainsNothing()
        {
            // An empty track is valid data, not missing data - it just has nothing to hold back.
            Assert.AreEqual(50, TimelineDragMath.ClampSlip(50, int.MaxValue, int.MinValue, 20));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ClampSlip_SpanShorterThanItsContent_RefusesTheWholeGesture()
        {
            // Keys reach local 30 in a span only 20 frames long (a start-edge trim can leave this).
            Assert.AreEqual(0, TimelineDragMath.ClampSlip(5, 0, 30, 20));
        }
    }
}
