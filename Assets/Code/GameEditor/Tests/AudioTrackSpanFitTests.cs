using BH.GameEditor.Operations.Audio;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Primitives;
using NUnit.Framework;
using BH.SDK.Rules;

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
            // FrameDuration is a COUNT, so a track whose start is 900 frames into a 1000-frame
            // level has exactly the remaining 100 frames of room, not 101.
            var start = FrameRules.MinFrame + 900;
            var result = OpLevelAudioTrackSpanFit.Fit(Span(start, 1), 60f, 0f, 1f, Framerate, 1000);

            Assert.AreEqual(start, result.StartFrame);
            Assert.AreEqual(100, result.FrameDuration);
            Assert.AreEqual(FrameRules.EndBoundaryOf(1000), result.EndFrame);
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
        // ==================== Fit Level ====================

        // The "Fit Level" button asks this same math with the level's own end taken out of the
        // answer - MaxFrameDuration stands in for a level that has not grown yet - and then derives
        // the length the level has to reach. Both halves live here rather than in the view, which is
        // where the old "how long is this really" derivations used to drift apart.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Unclamped_IgnoresALevelTooShortForTheClip()
        {
            // A two-second clip at 60 fps needs 120 frames, and the level holds 30.
            var clipped = OpLevelAudioTrackSpanFit.Fit(Span(1, 1), 2f, 0f, 1f, Framerate, 30);
            var full = OpLevelAudioTrackSpanFit.Fit(Span(1, 1), 2f, 0f, 1f, Framerate,
                FrameRules.MaxFrameDuration);

            Assert.AreEqual(30, clipped.FrameDuration, "clipped by the level's end");
            Assert.AreEqual(120, full.FrameDuration, "the clip's own length");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void RequiredLevelLength_IsTheFullSpansLastFrame()
        {
            // Starting on frame 41, a 120-frame track ends on frame 160 - and a FrameDuration IS
            // its own last frame, since the timeline counts from one.
            var full = OpLevelAudioTrackSpanFit.Fit(Span(41, 1), 2f, 0f, 1f, Framerate,
                FrameRules.MaxFrameDuration);

            Assert.AreEqual(160, full.LastFrame);
            Assert.AreEqual(160, FrameRules.CountOf(full.LastFrame));
        }

        // What makes the button do nothing on a second press: once the level is long enough, the
        // clipped answer and the unclamped one are the same span, and a span equal to the one the
        // track already has is what the view skips.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AlreadyFitting_ProducesTheSpanItAlreadyHas()
        {
            var settled = Span(1, 120);
            var full = OpLevelAudioTrackSpanFit.Fit(settled, 2f, 0f, 1f, Framerate,
                FrameRules.MaxFrameDuration);
            var clipped = OpLevelAudioTrackSpanFit.Fit(settled, 2f, 0f, 1f, Framerate, 120);

            Assert.IsTrue(full.Equals(settled));
            Assert.IsTrue(clipped.Equals(settled));
        }

        // An OffsetTime skips part of the clip, so what is left to play is shorter - and the level
        // only has to reach the end of what is left, not the end of the whole file.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Unclamped_CountsOnlyWhatIsLeftAfterTheOffset()
        {
            var full = OpLevelAudioTrackSpanFit.Fit(Span(1, 1), 2f, 0.5f, 1f, Framerate,
                FrameRules.MaxFrameDuration);

            Assert.AreEqual(90, full.FrameDuration);
        }
    }
}
