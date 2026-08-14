using BH.Core.Extensions;
using BH.Core.Models;
using BH.Core.Models.KeyStates;
using BH.Core.Utils;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Values;
using NUnit.Framework;

namespace BH.Core.Tests
{
    // The regression these exist for: randomness used to be sampled at (frame, min, max), so every
    // object sharing a range drew the same number and a hundred bullets scattered across a rect
    // landed on one point. Anything here failing means the key stopped carrying what an author
    // changes - which is the whole feature, not a detail.

    [TestFixture]
    public class RandomResolveTests
    {
        private const uint Seed = 4242u;
        private const int Frame = 10;

        private static Float2KeyState RectState(float min, float max) =>
            new(new Vector2Rect(min, min, max, max), Frame, 0f, EaseType.Linear);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetFloat2_SameKey_SameValue()
        {
            var state = RectState(-5f, 5f);
            var src = RandomSource.ForObject(Seed, 3, 0);

            var first = state.GetFloat2(src.Key(RandomTracks.Object_Position, Frame));
            var second = state.GetFloat2(src.Key(RandomTracks.Object_Position, Frame));

            Assert.AreEqual(first.x, second.x);
            Assert.AreEqual(first.y, second.y);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        // Layer here is the EFFECTIVE one - two objects differing only by an ancestor's layer land
        // on different numbers, which is what LayerMathTests' native-overload cases feed.
        public void GetFloat2_DifferentLayer_DifferentValue()
        {
            var state = RectState(-5f, 5f);

            var first = state.GetFloat2(RandomSource.ForObject(Seed, 3, 0).Key(RandomTracks.Object_Position, Frame));
            var second = state.GetFloat2(RandomSource.ForObject(Seed, 4, 0).Key(RandomTracks.Object_Position, Frame));

            Assert.AreNotEqual(first.x, second.x);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetFloat2_DifferentStartFrame_DifferentValue()
        {
            var state = RectState(-5f, 5f);

            var first = state.GetFloat2(RandomSource.ForObject(Seed, 3, 0).Key(RandomTracks.Object_Position, Frame));
            var second = state.GetFloat2(RandomSource.ForObject(Seed, 3, 60).Key(RandomTracks.Object_Position, Frame));

            Assert.AreNotEqual(first.x, second.x);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetFloat2_DifferentSeed_DifferentValue()
        {
            var state = RectState(-5f, 5f);
            var key = RandomTracks.Object_Position;

            var first = state.GetFloat2(RandomSource.ForObject(Seed, 3, 0).Key(key, Frame));
            var second = state.GetFloat2(RandomSource.ForObject(Seed + 1, 3, 0).Key(key, Frame));

            Assert.AreNotEqual(first.x, second.x);
        }

        // Position and Scale are the pair an author is most likely to give identical ranges.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetFloat2_DifferentTrack_DifferentValue()
        {
            var state = RectState(-5f, 5f);
            var src = RandomSource.ForObject(Seed, 3, 0);

            var position = state.GetFloat2(src.Key(RandomTracks.Object_Position, Frame));
            var scale = state.GetFloat2(src.Key(RandomTracks.Object_Scale, Frame));

            Assert.AreNotEqual(position.x, scale.x);
        }

        // A square range is the case the old permutation-of-noise-arguments scheme got wrong: with
        // min.x == min.y and max.x == max.y there is nothing left to tell the axes apart except the
        // channel.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetFloat2_SquareRange_AxesDiffer()
        {
            var state = RectState(-5f, 5f);
            var value = state.GetFloat2(RandomSource.ForObject(Seed, 3, 0).Key(RandomTracks.Object_Position, Frame));

            Assert.AreNotEqual(value.x, value.y);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetFloat2_RectRange_StaysInsideBounds()
        {
            var state = RectState(-5f, 5f);

            for (var layer = 0; layer < 64; layer++)
            {
                var value = state.GetFloat2(RandomSource.ForObject(Seed, layer, 0).Key(RandomTracks.Object_Position, Frame));

                Assert.GreaterOrEqual(value.x, -5f);
                Assert.LessOrEqual(value.x, 5f);
                Assert.GreaterOrEqual(value.y, -5f);
                Assert.LessOrEqual(value.y, 5f);
            }
        }

        // Level-global tracks have no layer or start frame at all, so the track id alone is what
        // keeps two of them apart on the same frame.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetFloat2_GlobalSource_TrackSeparatesValues()
        {
            var state = RectState(-5f, 5f);
            var src = RandomSource.Global(Seed);

            var cameraPosition = state.GetFloat2(src.Key(RandomTracks.Camera_Position, Frame));
            var cameraPivot = state.GetFloat2(src.Key(RandomTracks.Camera_Pivot, Frame));

            Assert.AreNotEqual(cameraPosition.x, cameraPivot.x);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void WithTrack_KeepsEverythingButTheTrack()
        {
            var key = RandomSource.ForObject(Seed, 3, 60).Key(RandomTracks.Object_Position, Frame);
            var moved = key.WithTrack(RandomTracks.Object_Scale);

            Assert.AreEqual(key.Seed, moved.Seed);
            Assert.AreEqual(key.Layer, moved.Layer);
            Assert.AreEqual(key.StartFrame, moved.StartFrame);
            Assert.AreEqual(key.Frame, moved.Frame);
            Assert.AreEqual(RandomTracks.Object_Scale, moved.Track);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Effect_TrackPerProperty_DiffersByPropertyIndex()
        {
            Assert.AreNotEqual(RandomTracks.Effect(EffectGameStatic.Index_LifetimeBounds),
                RandomTracks.Effect(EffectGameStatic.Index_Pivot));
        }
    }
}
