using BH.GameEditor.Operations.LevelKeyframes;
using BH.SDK.Models;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using NUnit.Framework;

namespace BH.GameEditor.Tests
{
    /// <summary> The first key of an empty player track plays exactly as the empty track did, so
    /// adding it changes nothing on screen. </summary>
    [TestFixture]
    public class PlayerKeyDefaultsTests
    {
        private const int Frame = 30;

        private sealed class VisibleProbe : OpPlayerKeyVisible
        {
            public BoolKey Build(Level level, int frame) => BuildNewKeyframe(level, frame);
        }

        private sealed class ControlProbe : OpPlayerKeyControl
        {
            public BoolKey Build(Level level, int frame) => BuildNewKeyframe(level, frame);
        }

        private sealed class CollisionProbe : OpPlayerKeyCollision
        {
            public BoolKey Build(Level level, int frame) => BuildNewKeyframe(level, frame);
        }

        private sealed class SizeProbe : OpPlayerKeySize
        {
            public FloatKey Build(Level level, int frame) => BuildNewKeyframe(level, frame);
        }

        private sealed class SpeedProbe : OpPlayerKeySpeed
        {
            public FloatKey Build(Level level, int frame) => BuildNewKeyframe(level, frame);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EmptyFlagTracks_StartOn()
        {
            var level = new Level();

            var visible = new VisibleProbe().Build(level, Frame);
            var control = new ControlProbe().Build(level, Frame);
            var collision = new CollisionProbe().Build(level, Frame);

            Assert.IsTrue(visible.Value, "visible");
            Assert.IsTrue(control.Value, "control");
            Assert.IsTrue(collision.Value, "collision");
            Assert.AreEqual(Frame, visible.Frame);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EmptyMultiplierTracks_StartNeutral()
        {
            var level = new Level();

            var size = new SizeProbe().Build(level, Frame);
            var speed = new SpeedProbe().Build(level, Frame);

            Assert.AreEqual(ValueRules.DefaultPlayerSize, ((FloatValue)size.Value).Value, 1e-6f, "size");
            Assert.AreEqual(ValueRules.DefaultPlayerSpeed, ((FloatValue)speed.Value).Value, 1e-6f, "speed");
            Assert.AreEqual(Frame, size.Frame);
        }

        // A non-empty track still copies its nearest key, the default is for the first key only.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void NonEmptyTrack_CopiesTheNearestKey()
        {
            var level = new Level();
            level.Game.PlayerEvents.Visibilities.Add(new BoolKey(false, 10));
            level.Game.PlayerEvents.Sizes.Add(new FloatKey(new FloatValue(2.5f), 10));

            var visible = new VisibleProbe().Build(level, Frame);
            var size = new SizeProbe().Build(level, Frame);

            Assert.IsFalse(visible.Value);
            Assert.AreEqual(2.5f, ((FloatValue)size.Value).Value, 1e-6f);
        }
    }
}
