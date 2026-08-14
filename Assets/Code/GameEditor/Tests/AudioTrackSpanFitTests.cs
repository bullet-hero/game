using BH.GameEditor.Operations.Audio;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Primitives;
using NUnit.Framework;

namespace BH.GameEditor.Tests
{
    /// <summary>
    /// OpLevelAudioTrackSpanFit.Fit - the whole "stretch this track to its clip" decision, kept as a
    /// static so it can be pinned without a Level. Everything here is in level frames: how much clip
    /// is left is a clip-seconds question, how long that takes is a level-seconds one, and Speed is
    /// what converts between them.
    /// </summary>
    [TestFixture]
    public class AudioTrackSpanFitTests
    {
        private const int Framerate = 60;
        private const int FrameDuration = 100_000;

        private static FrameSpan Span(int start, int duration, FrameAnchor anchors = FrameAnchor.None) =>
            new(start, duration, anchors);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NormalSpeed_CoversTheWholeClip()
        {
            var result = OpLevelAudioTrackSpanFit.Fit(Span(10, 1), 2f, 0f, 1f, Framerate, FrameDuration);

            Assert.AreEqual(10, result.StartFrame);
            Assert.AreEqual(120, result.FrameDuration);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void DoubleSpeed_HalvesTheDuration()
        {
            var result = OpLevelAudioTrackSpanFit.Fit(Span(0, 1), 2f, 0f, 2f, Framerate, FrameDuration);

            Assert.AreEqual(60, result.FrameDuration);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void HalfSpeed_DoublesTheDuration()
        {
            var result = OpLevelAudioTrackSpanFit.Fit(Span(0, 1), 2f, 0f, 0.5f, Framerate, FrameDuration);

            Assert.AreEqual(240, result.FrameDuration);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void OffsetTime_ShortensByWhatIsAlreadySkipped()
        {
            var result = OpLevelAudioTrackSpanFit.Fit(Span(0, 1), 2f, 0.5f, 1f, Framerate, FrameDuration);

            Assert.AreEqual(90, result.FrameDuration);
        }

        // Reversed, the track starts at the clip's END and walks back, so OffsetTime skips the tail
        // rather than the head - the amount left to play is the same either way.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NegativeSpeed_MeasuresTheSameAmountOfClip()
        {
            var forward = OpLevelAudioTrackSpanFit.Fit(Span(0, 1), 2f, 0.5f, 1f, Framerate, FrameDuration);
            var reverse = OpLevelAudioTrackSpanFit.Fit(Span(0, 1), 2f, 0.5f, -1f, Framerate, FrameDuration);

            Assert.AreEqual(90, forward.FrameDuration);
            Assert.AreEqual(forward.FrameDuration, reverse.FrameDuration);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NegativeDoubleSpeed_HalvesTheDuration()
        {
            var result = OpLevelAudioTrackSpanFit.Fit(Span(0, 1), 2f, 0f, -2f, Framerate, FrameDuration);

            Assert.AreEqual(60, result.FrameDuration);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void PartialFrame_RoundsUpSoTheTailIsNotCut()
        {
            // 1.005s at 60fps is 60.3 frames - 60 would end just before the clip does.
            var result = OpLevelAudioTrackSpanFit.Fit(Span(0, 1), 1.005f, 0f, 1f, Framerate, FrameDuration);

            Assert.AreEqual(61, result.FrameDuration);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void PastTheEndOfTheLevel_IsCutAtTheEndBoundary()
        {
            // FrameDuration is the level's exclusive end, so a track starting at 900 in a 1000-frame
            // level has exactly 100 frames of room, not 101.
            var result = OpLevelAudioTrackSpanFit.Fit(Span(900, 1), 60f, 0f, 1f, Framerate, 1000);

            Assert.AreEqual(900, result.StartFrame);
            Assert.AreEqual(100, result.FrameDuration);
            Assert.AreEqual(1000, result.EndFrame);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NothingLeftToPlay_FallsBackToOneFrame()
        {
            // OffsetTime already past the end of the clip.
            var result = OpLevelAudioTrackSpanFit.Fit(Span(5, 40), 2f, 5f, 1f, Framerate, FrameDuration);

            Assert.AreEqual(1, result.FrameDuration);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FrozenTrack_FallsBackToOneFrame()
        {
            var result = OpLevelAudioTrackSpanFit.Fit(Span(5, 40), 2f, 0f, 0f, Framerate, FrameDuration);

            Assert.AreEqual(1, result.FrameDuration);
        }

        // Whether an edge follows the parent is authored intent about that edge - fitting a length
        // is not a statement about it either way.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AnchorsSurvive()
        {
            var anchors = FrameAnchor.Start | FrameAnchor.End;
            var result = OpLevelAudioTrackSpanFit.Fit(Span(10, 1, anchors), 2f, 0f, 1f, Framerate, FrameDuration);

            Assert.AreEqual(anchors, result.Anchors);
        }
    }
}
