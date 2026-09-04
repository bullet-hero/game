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
    }
}
