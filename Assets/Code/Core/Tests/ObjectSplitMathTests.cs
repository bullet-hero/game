using BH.Core.Utils;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Primitives;
using NUnit.Framework;
using BH.SDK.Rules;

namespace BH.Core.Tests
{
    /// <summary>
    /// ObjectSplitMath - the whole "cut this in two at frame N" decision, kept static so the rules
    /// can be pinned without a Level. The one worth reading twice is where a keyframe sitting
    /// exactly ON the cut goes: right, as the right half's own FIRST local frame, because a span is
    /// half-open and the cut frame is the right half's first frame rather than the left half's last.
    /// </summary>
    [TestFixture]
    public class ObjectSplitMathTests
    {
        private static FrameSpan Span(int start, int duration, FrameAnchor anchors = FrameAnchor.None) =>
            new(start, duration, anchors);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Classify_CutInsideSpan_IsBoth()
        {
            Assert.AreEqual(SplitSide.Both, ObjectSplitMath.Classify(Span(10, 20), 15));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Classify_CutOnStart_IsRightOnly()
        {
            // The cut names the right half's first frame, and that is already this span's own first
            // frame - there is no left half to make.
            Assert.AreEqual(SplitSide.RightOnly, ObjectSplitMath.Classify(Span(10, 20), 10));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Classify_CutOnEndBoundary_IsLeftOnly()
        {
            // EndFrame is exclusive, so a cut there falls past every frame this span covers.
            Assert.AreEqual(SplitSide.LeftOnly, ObjectSplitMath.Classify(Span(10, 20), 30));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Classify_CutOnLastFrame_IsBoth()
        {
            // The last frame IS inside the span, so cutting there leaves a one-frame right half.
            Assert.AreEqual(SplitSide.Both, ObjectSplitMath.Classify(Span(10, 20), 29));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SplitSpan_HalvesAreContiguousAndCoverTheOriginal()
        {
            ObjectSplitMath.SplitSpan(Span(10, 20), 15, out var left, out var right);

            Assert.AreEqual(10, left.StartFrame);
            Assert.AreEqual(15, left.EndFrame);
            Assert.AreEqual(15, right.StartFrame);
            Assert.AreEqual(30, right.EndFrame);
            Assert.AreEqual(20, left.FrameDuration + right.FrameDuration);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SplitSpan_AnchorsFollowTheirOwnEdge()
        {
            ObjectSplitMath.SplitSpan(Span(10, 20, FrameAnchor.Both), 15, out var left, out var right);

            Assert.IsTrue(left.IsAnchoredStart, "the left half still starts where the original did");
            Assert.IsFalse(left.IsAnchoredEnd, "its end is an authored cut now, not the parent's edge");
            Assert.IsFalse(right.IsAnchoredStart);
            Assert.IsTrue(right.IsAnchoredEnd);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void MapKeyframe_BeforeCut_StaysLeftUnrenumbered()
        {
            var moved = ObjectSplitMath.MapKeyframe(Span(10, 20), 15, 3, out var rightLocal);

            Assert.IsFalse(moved);
            Assert.AreEqual(3, rightLocal, "the left half keeps the original StartFrame, so nothing shifts");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void MapKeyframe_ExactlyOnCut_GoesRightAtItsFirstFrame()
        {
            var span = Span(10, 20);

            // The key sitting exactly ON the cut, addressed the way a keyframe is - local to its
            // own span - lands on the right half's own FIRST frame, not on an offset of zero.
            var moved = ObjectSplitMath.MapKeyframe(span, 15, span.ToLocalFrame(15), out var rightLocal);

            Assert.IsTrue(moved);
            Assert.AreEqual(FrameRules.MinFrame, rightLocal);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void MapKeyframe_AfterCut_IsRebasedOntoTheRightHalf()
        {
            var moved = ObjectSplitMath.MapKeyframe(Span(10, 20), 15, 12, out var rightLocal);

            Assert.IsTrue(moved);
            Assert.AreEqual(7, rightLocal);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void MapKeyframe_EveryFrameLandsOnExactlyOneHalf()
        {
            var span = Span(10, 20);
            const int cut = 17;

            var right = FrameSpan.FromBounds(cut, span.EndFrame);

            for (var local = FrameRules.MinFrame;
                 local <= FrameRules.LastFrameOf(span.FrameDuration);
                 local++)
            {
                var moved = ObjectSplitMath.MapKeyframe(span, cut, local, out var rightLocal);
                var global = span.ToGlobalFrame(local);

                if (moved)
                    Assert.AreEqual(global, right.ToGlobalFrame(rightLocal),
                        $"local {local} lost its place in time");
                else
                    Assert.Less(global, cut, $"local {local} stayed left of a cut it is not left of");
            }
        }
    }
}
