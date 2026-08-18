using BH.Core.Models.Instances;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Rules;
using NUnit.Framework;

namespace BH.Core.Tests
{
    /// <summary>
    /// AudioInstance is the runtime mirror of a LevelTrack, and BuildAudioJob reads nothing else -
    /// a field that stops being copied here goes silently missing at playback rather than failing.
    /// </summary>
    [TestFixture]
    public class AudioInstanceTests
    {
        private const int Framerate = 60;
        private const float Epsilon = 0.0001f;

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Constructor_CarriesTheTracksOwnPlaybackFields()
        {
            var track = new LevelTrack(new AudioId(1), new AudioResourceId(-1),
                FrameSpan.FromBounds(30, 90), 1.25f, -1.5f, 0.5f, 2, "track", new LevelTrackEffects());

            var instance = new AudioInstance(track, Framerate);

            Assert.AreEqual(1.25f, instance.OffsetTime, Epsilon);
            Assert.AreEqual(-1.5f, instance.Speed, Epsilon);
            Assert.AreEqual(0.5f, instance.Volume, Epsilon);
            Assert.AreEqual(2, instance.AudioLayer);
            Assert.AreEqual(30, instance.StartFrame);
            Assert.AreEqual(90, instance.EndFrame);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void DefaultTrack_PlaysAtNormalSpeedAndFullVolume()
        {
            var instance = new AudioInstance(new LevelTrack(), Framerate);

            Assert.AreEqual(AudioRules.SpeedDefault, instance.Speed, Epsilon);
            // A fader defaulting to anything but 1 would quieten every track ever authored without
            // one - the whole point of it is that a track nobody touched sounds exactly as before.
            Assert.AreEqual(AudioRules.VolumeDefault, instance.Volume, Epsilon);
        }
    }
}
