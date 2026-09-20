using BH.Services.GameEditor.Timelines.Utils;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    /// <summary>
    /// TimelineItemGeometry - the frame-space/pixel-space split behind a keyframe marker. The two
    /// cases worth pinning: a pinned width does not move the marker off its own frame at any zoom,
    /// and an item sized in frame space keeps exactly the geometry it had before the split existed.
    /// </summary>
    [TestFixture]
    public class TimelineItemGeometryTests
    {
        private const float PointWidthFrames = 1f;
        private const float PointWidthPx = 16f;

        // Where a point marker's centre lands, in content pixels, for a keyframe on that frame.
        private static float CenterPx(int frame, float frameWidth, float startPadFrames, float fixedWidthPx)
        {
            var widthPx = TimelineItemGeometry.ResolveWidthPx(PointWidthFrames, frameWidth, fixedWidthPx);
            var leftPx = TimelineItemGeometry.ResolveLeftPx(frame - PointWidthFrames * 0.5f,
                PointWidthFrames, frameWidth, startPadFrames, widthPx);
            return leftPx + widthPx * 0.5f;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveWidthPx_WithoutAPin_IsFrameSpace()
        {
            Assert.AreEqual(60f, TimelineItemGeometry.ResolveWidthPx(3f, 20f, 0f));
            Assert.AreEqual(6f, TimelineItemGeometry.ResolveWidthPx(3f, 2f, 0f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveWidthPx_Pinned_IgnoresTheZoom()
        {
            Assert.AreEqual(PointWidthPx, TimelineItemGeometry.ResolveWidthPx(PointWidthFrames, 0.2f, PointWidthPx));
            Assert.AreEqual(PointWidthPx, TimelineItemGeometry.ResolveWidthPx(PointWidthFrames, 200f, PointWidthPx));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ResolveLeftPx_WithoutAPin_IsUnchangedFrameSpace()
        {
            // The pre-split formula: (StartX + startPad) * frameWidth, no centering offset at all.
            var widthPx = TimelineItemGeometry.ResolveWidthPx(4f, 20f, 0f);
            Assert.AreEqual((10f + 1f) * 20f,
                TimelineItemGeometry.ResolveLeftPx(10f, 4f, 20f, 1f, widthPx));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ResolveLeftPx_Pinned_KeepsTheMarkerOnItsOwnFrame()
        {
            // Same keyframe, three zooms: its centre is always frame*frameWidth from the content
            // origin (+ the start pad), which is what "the marker stands for that frame" means.
            foreach (var scale in new[] { 0.1f, 1f, 8f })
            {
                var frameWidth = 20f * scale;
                Assert.AreEqual((7f + 1f) * frameWidth, CenterPx(7, frameWidth, 1f, PointWidthPx), 1e-3f,
                    $"scale {scale}");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveHitToleranceFrames_MatchesHalfTheDrawnMarker()
        {
            // 16px marker at 2px per frame - four frames on either side are within it.
            Assert.AreEqual(4f, TimelineItemGeometry.ResolveHitToleranceFrames(PointWidthPx, 2f), 1e-4f);
            Assert.AreEqual(0f, TimelineItemGeometry.ResolveHitToleranceFrames(0f, 2f));
            Assert.AreEqual(0f, TimelineItemGeometry.ResolveHitToleranceFrames(PointWidthPx, 0f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryGetDistanceToCenter_OutsideTheBox_IsRefused()
        {
            Assert.IsTrue(TimelineItemGeometry.TryGetDistanceToCenter(108f, 100f, 16f, out var inside));
            Assert.AreEqual(0f, inside, 1e-4f);

            Assert.IsFalse(TimelineItemGeometry.TryGetDistanceToCenter(99f, 100f, 16f, out _));
            Assert.IsFalse(TimelineItemGeometry.TryGetDistanceToCenter(117f, 100f, 16f, out _));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveLabelOffsetPx_ClipStartOnScreen_IsAnchoredToTheStart()
        {
            // The resting state of every clip that fits, and of every one scrolled past on the
            // right: the label sits where it always did.
            Assert.AreEqual(0f, TimelineItemGeometry.ResolveLabelOffsetPx(400f, 200f, 300f));
            Assert.AreEqual(0f, TimelineItemGeometry.ResolveLabelOffsetPx(300f, 200f, 300f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveLabelOffsetPx_ClipStartOffScreen_FollowsTheViewportEdge()
        {
            // A clip running from 100 to 900 with the viewport starting at 300: the label slides
            // 200px in, i.e. onto the viewport's own left edge - the middle of the clip while the
            // middle is what is visible, its end once only the end is.
            Assert.AreEqual(200f, TimelineItemGeometry.ResolveLabelOffsetPx(100f, 800f, 300f));
            Assert.AreEqual(750f, TimelineItemGeometry.ResolveLabelOffsetPx(100f, 800f, 850f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveLabelOffsetPx_NeverLeavesTheClip()
        {
            // Overscan queries clips wholly to the left of the viewport; the label stops at the
            // clip's own right edge rather than running on into the ones after it.
            Assert.AreEqual(800f, TimelineItemGeometry.ResolveLabelOffsetPx(100f, 800f, 5000f));
            Assert.AreEqual(0f, TimelineItemGeometry.ResolveLabelOffsetPx(100f, 0f, 5000f));
        }

        // THE REVEAL IS THE OTHER HALF OF THE SLIDING LABEL. Selecting an object used to scroll to
        // its first frame, which for anything longer than the viewport threw away the stretch of
        // level the author was reading - to show a name that the sliding label would have brought
        // into view from any fraction of the clip. What these pin is that the scroll is the SMALLEST
        // one that leaves a readable amount on screen, and that an item already showing that much
        // does not move at all.
        //
        // Numbers read as: a viewport 1000 wide starting at `viewportLeft`, and a clip [left, right).

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryResolveRevealScrollX_ItemAlreadyReadable_DoesNotScroll()
        {
            // Wholly inside, and hanging off each edge by less than the margin it owes.
            Assert.IsFalse(TimelineItemGeometry.TryResolveRevealScrollX(200f, 400f, 0f, 1000f, 96f, out _));
            Assert.IsFalse(TimelineItemGeometry.TryResolveRevealScrollX(-500f, 200f, 0f, 1000f, 96f, out _));
            Assert.IsFalse(TimelineItemGeometry.TryResolveRevealScrollX(800f, 5000f, 0f, 1000f, 96f, out _));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryResolveRevealScrollX_ASliverOnTheLeftEdge_PullsBackByTheMargin()
        {
            // The clip starts far off screen and only 10px of its end is visible: the scroll goes
            // back to where 96px of it are, NOT to the clip's own start at -4000.
            Assert.IsTrue(TimelineItemGeometry.TryResolveRevealScrollX(-4000f, 1010f, 1000f, 1000f, 96f,
                out var scrollX));
            Assert.AreEqual(914f, scrollX);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryResolveRevealScrollX_ASliverOnTheRightEdge_PushesForwardByTheMargin()
        {
            // The clip begins 10px before the viewport ends and runs on for a mile - the label is
            // anchored at that start, so the scroll only has to uncover the margin after it.
            Assert.IsTrue(TimelineItemGeometry.TryResolveRevealScrollX(1990f, 6000f, 1000f, 1000f, 96f,
                out var scrollX));
            Assert.AreEqual(1086f, scrollX);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryResolveRevealScrollX_AnItemNarrowerThanTheMargin_IsRevealedWhole()
        {
            // Every point item is this case: a pinned 16px marker can never show 96px of itself, and
            // asking for it would scroll past the marker instead of onto it.
            Assert.IsTrue(TimelineItemGeometry.TryResolveRevealScrollX(2000f, 2016f, 1000f, 1000f, 96f,
                out var scrollX));
            Assert.AreEqual(1016f, scrollX);

            Assert.IsTrue(TimelineItemGeometry.TryResolveRevealScrollX(-100f, -84f, 0f, 1000f, 96f,
                out scrollX));
            Assert.AreEqual(-100f, scrollX);
        }

        // A viewport narrower than the margin is a phone in portrait with both panels open. Asking
        // for more than it can hold would make the two branches disagree and the reveal oscillate.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryResolveRevealScrollX_NeverAsksForMoreThanTheViewportHolds()
        {
            Assert.IsTrue(TimelineItemGeometry.TryResolveRevealScrollX(-4000f, 1010f, 1000f, 40f, 96f,
                out var scrollX));
            Assert.AreEqual(970f, scrollX);

            Assert.IsFalse(TimelineItemGeometry.TryResolveRevealScrollX(500f, 5000f, 500f, 40f, 96f, out _));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryResolveRevealScrollX_WithNoViewport_ScrollsNothing()
        {
            // Layout not computed yet - BaseTimelineView reads NaN as zero, and a zero-width
            // viewport can satisfy nothing.
            Assert.IsFalse(TimelineItemGeometry.TryResolveRevealScrollX(0f, 100f, 0f, 0f, 96f, out _));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void PinnedMarker_ZoomedOut_StaysClickable()
        {
            // 0.1 px per frame: a marker sized in frame space is a tenth of a pixel wide and no
            // click can land on it. Pinned, it is 16px and a click one pixel off its centre hits.
            const float frameWidth = 0.1f;
            var centre = CenterPx(500, frameWidth, 1f, PointWidthPx);
            var widthPx = TimelineItemGeometry.ResolveWidthPx(PointWidthFrames, frameWidth, PointWidthPx);
            var leftPx = centre - widthPx * 0.5f;

            Assert.IsTrue(TimelineItemGeometry.TryGetDistanceToCenter(centre + 1f, leftPx, widthPx, out _));
            Assert.IsFalse(TimelineItemGeometry.TryGetDistanceToCenter(centre + 1f, centre - 0.05f,
                TimelineItemGeometry.ResolveWidthPx(PointWidthFrames, frameWidth, 0f), out _));
        }

        // ==================== The cell rule ====================

        // ToFrameCell is what every click-to-frame surface goes through, and the property it has to
        // hold is that it AGREES WITH ResolveLeftPx: whatever pixel a frame is drawn from, up to the
        // last pixel before the next frame, answers with that frame. Rounding answered with the
        // nearest boundary instead, which put a created keyframe one frame left of the pointer.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        [TestCase(1f, 0)]
        [TestCase(1f, 5)]
        [TestCase(8f, 0)]
        [TestCase(8f, 5)]
        [TestCase(37.5f, -1)]
        public void ToFrameCell_AnswersTheCellTheFrameIsDrawnIn(float frameWidth, int contentOffsetFrames)
        {
            for (var frame = 1; frame <= 4; frame++)
            {
                var leftPx = (frame + contentOffsetFrames) * frameWidth;

                Assert.AreEqual(frame, TimelineItemGeometry.ToFrameCell(leftPx, frameWidth, contentOffsetFrames),
                    "the frame's own first pixel");
                Assert.AreEqual(frame, TimelineItemGeometry.ToFrameCell(leftPx + frameWidth * 0.5f,
                    frameWidth, contentOffsetFrames), "the middle of the cell, where its number is drawn");
                Assert.AreEqual(frame, TimelineItemGeometry.ToFrameCell(leftPx + frameWidth * 0.99f,
                    frameWidth, contentOffsetFrames), "the last pixel before the next frame");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToFrameCell_NeverAnswersTheFrameLeftOfThePointer()
        {
            const float frameWidth = 20f;
            const int offset = 0;

            // Half a cell past frame 3's own start is still frame 3 - this is the exact position
            // rounding used to answer 4 at, and the neighbouring one it answered 3 at.
            Assert.AreEqual(3, TimelineItemGeometry.ToFrameCell(3 * frameWidth + 10f, frameWidth, offset));
            Assert.AreEqual(2, TimelineItemGeometry.ToFrameCell(3 * frameWidth - 1f, frameWidth, offset));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToFrameCell_ADegenerateZoomAnswersTheOrigin()
        {
            // Below the epsilon every pixel is every frame; answering the offset keeps the caller's
            // clamp in charge rather than dividing by something near zero.
            Assert.AreEqual(4, TimelineItemGeometry.ToFrameCell(1234f, 0f, 4));
        }
    }
}
