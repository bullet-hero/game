using BH.GameEditor.Operations.Audio;
using BH.SDK.Rules;
using NUnit.Framework;

namespace BH.GameEditor.Tests
{
    /// <summary>
    /// OpLevelAudioTrackSplit.SplitOffsetTime - where inside the clip the right half of a cut
    /// starts. A track carries two independent positions (where it sits on the level timeline, and
    /// where its playhead sits inside the clip), and cutting one is exactly the moment the second
    /// has to be advanced by what the left half consumed.
    /// </summary>
    [TestFixture]
    public class AudioTrackSplitTests
    {
        private const int Framerate = 60;

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NormalSpeed_AdvancesByRealTime()
        {
            var result = OpLevelAudioTrackSplit.SplitOffsetTime(0f, 120, 1f, Framerate);

            Assert.AreEqual(2f, result, 1e-5f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void DoubleSpeed_ConsumesTwiceTheClip()
        {
            var result = OpLevelAudioTrackSplit.SplitOffsetTime(0f, 120, 2f, Framerate);

            Assert.AreEqual(4f, result, 1e-5f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ReversedTrack_AdvancesJustTheSame()
        {
            // OffsetTime is measured from whichever end Speed makes the track start at, so what
            // grows is the distance travelled from that end - at |Speed| either way.
            var forward = OpLevelAudioTrackSplit.SplitOffsetTime(1f, 60, 1.5f, Framerate);
            var reversed = OpLevelAudioTrackSplit.SplitOffsetTime(1f, 60, -1.5f, Framerate);

            Assert.AreEqual(forward, reversed, 1e-5f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FrozenTrack_KeepsItsOffset()
        {
            // Speed 0 is one silent instant held forever - there is no clip time to consume.
            var result = OpLevelAudioTrackSplit.SplitOffsetTime(3f, 600, 0f, Framerate);

            Assert.AreEqual(3f, result, 1e-5f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ExistingOffset_IsAddedTo_NotReplaced()
        {
            var result = OpLevelAudioTrackSplit.SplitOffsetTime(-2f, 180, 1f, Framerate);

            Assert.AreEqual(1f, result, 1e-5f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Result_StaysInsideTheFormatsOwnBounds()
        {
            var result = OpLevelAudioTrackSplit.SplitOffsetTime(3000f, 600_000, 2f, Framerate);

            Assert.AreEqual(AudioRules.MaxOffsetTime, result, 1e-5f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ZeroFramerate_ChangesNothing()
        {
            var result = OpLevelAudioTrackSplit.SplitOffsetTime(1.5f, 120, 1f, 0);

            Assert.AreEqual(1.5f, result, 1e-5f);
        }
    }
}
