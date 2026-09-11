using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Events;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using NUnit.Framework;

namespace BH.Core.Tests
{
    public class FrameDurationMathTests
    {
        private static Level MakeLevel() => new();

        // endFrame is EXCLUSIVE, like every span in the format: an object passed (10, 100) covers
        // frames 10..99.
        private static void AddObject(Level level, int id, int startFrame, int endFrame)
        {
            var obj = new RectObject
            {
                ObjectId = new ObjectId(id),
                Span = FrameSpan.FromBounds(F(startFrame), F(endFrame)),
            };
            level.Game.Objects.Add(obj.ObjectId, obj);
        }
        // Frames are given as OFFSETS from the timeline's first frame - F puts one on the
        // timeline - so these expectations state what the math DOES rather than where the
        // timeline starts.
        private static int F(int offset) => FrameRules.MinFrame + offset;

        private static void AddTrack(Level level, int id, int startFrame, int endFrame)
        {
            var track = new LevelTrack
            {
                AudioId = new AudioId(id),
                Span = FrameSpan.FromBounds(F(startFrame), F(endFrame)),
            };
            level.Audio.Tracks.Add(track.AudioId, track);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ClampFrameDuration_BelowMin_ReturnsMin()
        {
            Assert.AreEqual(FrameRules.MinFrameDuration, FrameDurationMath.ClampFrameDuration(0));
            Assert.AreEqual(FrameRules.MinFrameDuration, FrameDurationMath.ClampFrameDuration(-100));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ClampFrameDuration_AboveMax_ReturnsMax()
        {
            Assert.AreEqual(FrameRules.MaxFrameDuration, FrameDurationMath.ClampFrameDuration(int.MaxValue));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetContentFrameDuration_NullLevel_ReturnsMin()
        {
            Assert.AreEqual(FrameRules.MinFrameDuration, FrameDurationMath.GetContentFrameDuration(null));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetContentFrameDuration_EmptyLevel_ReturnsMin()
        {
            Assert.AreEqual(FrameRules.NoFrame, FrameDurationMath.GetLastContentFrame(MakeLevel()));
            Assert.AreEqual(FrameRules.MinFrameDuration, FrameDurationMath.GetContentFrameDuration(MakeLevel()));
        }

        // FrameDuration is a count, and a span's end is exclusive, so an object covering frames
        // 10..99 asks for exactly 100.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetContentFrameDuration_Objects_TakesLatestSpanEnd()
        {
            var level = MakeLevel();
            AddObject(level, 1, 0, 41);
            AddObject(level, 2, 10, 100);
            AddObject(level, 3, 5, 21);

            Assert.AreEqual(100, FrameDurationMath.GetContentFrameDuration(level));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetContentFrameDuration_AudioTrackOutlastsObjects_TakesTrack()
        {
            var level = MakeLevel();
            AddObject(level, 1, 0, 41);
            AddTrack(level, 1, 0, 501);

            Assert.AreEqual(501, FrameDurationMath.GetContentFrameDuration(level));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetContentFrameDuration_GlobalEventKeys_AreCounted()
        {
            var level = MakeLevel();
            AddObject(level, 1, 0, 41);

            level.Game.Events.Markers.Add(new Marker { Frame = F(120) });
            level.Game.Events.Checkpoints.Add(new Checkpoint { Frame = F(80) });
            level.Game.CameraEvents.Positions.Add(new PosKey { Frame = F(300) });
            level.Game.PlayerEvents.Visibilities.Add(new BoolKey { Frame = F(250) });

            Assert.AreEqual(F(300), FrameDurationMath.GetLastContentFrame(level));
            Assert.AreEqual(301, FrameDurationMath.GetContentFrameDuration(level));
        }

        // Per-object keyframes are local to their object, so they never push the answer past the
        // object's own span - see FrameDurationMath's own header comment.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetContentFrameDuration_LocalObjectKeys_DontExtendLength()
        {
            var level = MakeLevel();
            AddObject(level, 1, 100, 141);
            level.Game.Objects[new ObjectId(1)].Positions.Add(new PosKey { Frame = F(40) });

            Assert.AreEqual(141, FrameDurationMath.GetContentFrameDuration(level));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetContentFrameDuration_ContentPastMax_ClampsToMax()
        {
            var level = MakeLevel();
            AddObject(level, 1, 0, FrameRules.MaxFrameDuration + 1000);

            Assert.AreEqual(FrameRules.MaxFrameDuration, FrameDurationMath.GetContentFrameDuration(level));
        }
    }
}
