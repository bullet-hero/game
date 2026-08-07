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
    public class FrameLengthMathTests
    {
        private static Level MakeLevel() => new();

        private static void AddObject(Level level, int id, int startFrame, int endFrame)
        {
            var obj = new RectObject
            {
                ObjectId = new ObjectId(id),
                StartFrame = startFrame,
                EndFrame = endFrame,
            };
            level.Game.Objects.Add(obj.ObjectId, obj);
        }
        private static void AddTrack(Level level, int id, int startFrame, int endFrame)
        {
            var track = new LevelTrack
            {
                AudioId = new AudioId(id),
                StartFrame = startFrame,
                EndFrame = endFrame,
            };
            level.Audio.Tracks.Add(track.AudioId, track);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ClampFrameLength_BelowMin_ReturnsMin()
        {
            Assert.AreEqual(FrameRules.MinFrameLength, FrameLengthMath.ClampFrameLength(0));
            Assert.AreEqual(FrameRules.MinFrameLength, FrameLengthMath.ClampFrameLength(-100));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ClampFrameLength_AboveMax_ReturnsMax()
        {
            Assert.AreEqual(FrameRules.MaxFrameLength, FrameLengthMath.ClampFrameLength(int.MaxValue));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetContentFrameLength_NullLevel_ReturnsMin()
        {
            Assert.AreEqual(FrameRules.MinFrameLength, FrameLengthMath.GetContentFrameLength(null));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetContentFrameLength_EmptyLevel_ReturnsMin()
        {
            Assert.AreEqual(-1, FrameLengthMath.GetLastContentFrame(MakeLevel()));
            Assert.AreEqual(FrameRules.MinFrameLength, FrameLengthMath.GetContentFrameLength(MakeLevel()));
        }

        // FrameLength is a count, so an object ending exactly on frame 99 needs a length of 100.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetContentFrameLength_Objects_TakesLatestEndFramePlusOne()
        {
            var level = MakeLevel();
            AddObject(level, 1, 0, 40);
            AddObject(level, 2, 10, 99);
            AddObject(level, 3, 5, 20);

            Assert.AreEqual(100, FrameLengthMath.GetContentFrameLength(level));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetContentFrameLength_AudioTrackOutlastsObjects_TakesTrack()
        {
            var level = MakeLevel();
            AddObject(level, 1, 0, 40);
            AddTrack(level, 1, 0, 500);

            Assert.AreEqual(501, FrameLengthMath.GetContentFrameLength(level));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetContentFrameLength_GlobalEventKeys_AreCounted()
        {
            var level = MakeLevel();
            AddObject(level, 1, 0, 40);

            level.Game.Events.Markers.Add(new Marker { Frame = 120 });
            level.Game.Events.Checkpoints.Add(new Checkpoint { Frame = 80 });
            level.Game.CameraEvents.Positions.Add(new PosKey { Frame = 300 });
            level.Game.PlayerEvents.Visibles.Add(new BoolKey { Frame = 250 });

            Assert.AreEqual(300, FrameLengthMath.GetLastContentFrame(level));
            Assert.AreEqual(301, FrameLengthMath.GetContentFrameLength(level));
        }

        // Per-object keyframes are local to their object, so they never push the answer past the
        // object's own EndFrame - see FrameLengthMath's own header comment.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetContentFrameLength_LocalObjectKeys_DontExtendLength()
        {
            var level = MakeLevel();
            AddObject(level, 1, 100, 140);
            level.Game.Objects[new ObjectId(1)].Positions.Add(new PosKey { Frame = 40 });

            Assert.AreEqual(141, FrameLengthMath.GetContentFrameLength(level));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetContentFrameLength_ContentPastMax_ClampsToMax()
        {
            var level = MakeLevel();
            AddObject(level, 1, 0, FrameRules.MaxFrameLength + 1000);

            Assert.AreEqual(FrameRules.MaxFrameLength, FrameLengthMath.GetContentFrameLength(level));
        }
    }
}
