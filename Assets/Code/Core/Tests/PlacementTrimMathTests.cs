using BH.Core.Utils;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using NUnit.Framework;

namespace BH.Core.Tests
{
    /// <summary>
    /// PlacementTrimMath - the arithmetic that lets a prefab placement be trimmed and cut without
    /// the template restarting. Every case here is one statement said twice: the number
    /// <c>Span.StartFrame - PlacementOffset</c> is what a placement plays its template from, and no
    /// gesture that reshapes the placement is allowed to change it.
    /// </summary>
    [TestFixture]
    public class PlacementTrimMathTests
    {
        private static FrameSpan Span(int start, int duration, FrameAnchor anchors = FrameAnchor.None) =>
            new(start, duration, anchors);

        private static PrefabObject Placement(int start, int duration, int offset)
        {
            var placement = new PrefabObject { Span = Span(start, duration) };
            placement.PlacementOffset = offset;
            return placement;
        }

        /// <summary> Where a template-local frame lands on the level's own timeline. </summary>
        private static int Plays(int start, int offset, int localFrame)
            => start + (localFrame - FrameRules.MinFrame) - offset;

        // ==================== The bound ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void MaxOffsetFor_IsTheDistanceToTheFirstFrame()
        {
            // At this offset the template's own first frame lands exactly on frame 1. One more and
            // a materialized copy's span start falls below it, where FrameSpan clamps silently.
            Assert.AreEqual(99, PlacementTrimMath.MaxOffsetFor(Span(100, 60)));
            Assert.AreEqual(FrameRules.MinFrame, Plays(100, 99, FrameRules.MinFrame));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ClampOffset_HoldsAnInPointToWhatTheSpanCanCarry()
        {
            Assert.AreEqual(99, PlacementTrimMath.ClampOffset(5000, Span(100, 60)));
            Assert.AreEqual(40, PlacementTrimMath.ClampOffset(40, Span(100, 60)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ClampOffset_LeavesANegativeInPointAlone()
        {
            // Negative is an empty head - the template's content starts later than the placement.
            // Nothing can fall below frame 1 that way, so only the outer cap applies.
            Assert.AreEqual(-30, PlacementTrimMath.ClampOffset(-30, Span(100, 60)));
            Assert.AreEqual(FrameRules.MinPlacementOffset,
                PlacementTrimMath.ClampOffset(FrameRules.MinPlacementOffset - 1, Span(100, 60)));
        }

        // ==================== The instance origin ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void InstanceSpan_OfAPlacement_IsPulledBackByItsInPoint()
        {
            var span = PlacementTrimMath.InstanceSpan(Placement(100, 60, 10));

            Assert.AreEqual(90, span.StartFrame);
            Assert.AreEqual(60, span.FrameDuration);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void InstanceSpan_OfAnythingElse_IsTheAuthoredSpan()
        {
            var obj = new RectObject { Span = Span(100, 60) };

            Assert.AreEqual(obj.Span, PlacementTrimMath.InstanceSpan(obj));
            Assert.AreEqual(obj.Span, PlacementTrimMath.InstanceSpan(Placement(100, 60, 0)));
        }

        // The overload exists for the caller that is WRITING a span rather than reading one off the
        // object - an operation mirroring a span edit into LevelState, which may run before or after
        // the model half depending on the operation. That caller used to skip this arithmetic
        // altogether and re-derive a trimmed placement's origin as a plain S.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void InstanceSpan_OfASpanBeingWritten_IgnoresTheOneTheObjectStillHolds()
        {
            var placement = Placement(100, 60, 10);

            var span = PlacementTrimMath.InstanceSpan(placement, Span(200, 60));

            Assert.AreEqual(190, span.StartFrame);
            Assert.AreEqual(60, span.FrameDuration);
        }

        // ==================== The gestures ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void OffsetAfterStartTrim_KeepsEveryTemplateFrameWhereItWas()
        {
            var before = Span(100, 60);
            var after = FrameSpan.FromBounds(120, before.EndFrame);

            var offset = PlacementTrimMath.OffsetAfterStartTrim(10, before, after);

            Assert.AreEqual(30, offset);
            Assert.AreEqual(Plays(100, 10, 25), Plays(120, offset, 25));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void OffsetAfterStartTrim_DraggingTheEdgeBack_WalksTheInPointBack()
        {
            var before = Span(100, 60);
            var after = FrameSpan.FromBounds(90, before.EndFrame);

            Assert.AreEqual(0, PlacementTrimMath.OffsetAfterStartTrim(10, before, after));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void OffsetAfterSlip_MovesTheContentWithTheGesture()
        {
            // Dragging the body right by 5 moves what is on screen right by 5, so the in-point -
            // which is subtracted - walks the other way.
            var span = Span(100, 60);

            Assert.AreEqual(5, PlacementTrimMath.OffsetAfterSlip(10, 5, span));
            Assert.AreEqual(Plays(100, 10, 20) + 5, Plays(100, 5, 20));
        }

        // ==================== The cut ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SplitPlacement_TilesTheSpanAndKeepsTheContentStill()
        {
            var span = Span(100, 60);

            PlacementTrimMath.SplitPlacement(span, 10, 130, out var left, out var right, out var rightOffset);

            Assert.AreEqual(100, left.StartFrame);
            Assert.AreEqual(130, left.EndFrame, "the halves tile the original span");
            Assert.AreEqual(130, right.StartFrame);
            Assert.AreEqual(span.EndFrame, right.EndFrame);
            Assert.AreEqual(40, rightOffset);

            // The same template frame plays on the same level frame on both sides of the cut.
            Assert.AreEqual(Plays(100, 10, 45), Plays(right.StartFrame, rightOffset, 45));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SplitPlacement_AnchorsDivideWithTheirOwnEdge()
        {
            var span = Span(100, 60, FrameAnchor.Start | FrameAnchor.End);

            PlacementTrimMath.SplitPlacement(span, 0, 130, out var left, out var right, out _);

            Assert.IsTrue(left.IsAnchoredStart);
            Assert.IsFalse(left.IsAnchoredEnd);
            Assert.IsFalse(right.IsAnchoredStart);
            Assert.IsTrue(right.IsAnchoredEnd);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SplitPlacement_CuttingTwice_StillPlaysTheSameFrames()
        {
            // The invariant composes: a half cut again is still one template read from one point.
            var span = Span(100, 60);

            PlacementTrimMath.SplitPlacement(span, 0, 120, out _, out var right, out var rightOffset);
            PlacementTrimMath.SplitPlacement(right, rightOffset, 140, out _, out var tail, out var tailOffset);

            Assert.AreEqual(Plays(100, 0, 50), Plays(tail.StartFrame, tailOffset, 50));
        }
    }
}