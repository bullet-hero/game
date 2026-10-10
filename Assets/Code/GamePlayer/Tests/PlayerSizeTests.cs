using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.GamePlayer.Jobs;
using BH.GamePlayer.Models;
using BH.SDK.Models.Game;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using NUnit.Framework;
using Unity.Collections;

namespace BH.GamePlayer.Tests
{
    // Sizes is a MULTIPLIER of the avatar's own size, so an empty track must resolve to 1 (not 0) or older
    // levels lose their player. Run through BuildPlayerJob: the value must arrive where AvatarController
    // reads it.
    public class PlayerSizeTests
    {
        private const int Framerate = 60;

        // Frames are given as OFFSETS from the timeline's (or the span's) first frame - F puts
        // one on the timeline - so these tests pin what the code DOES rather than where the
        // timeline starts. See BH.SDK.Tests.FrameOriginTests for the origin itself.
        private static int F(int offset) => FrameRules.MinFrame + offset;

        private static float Resolve(int frame, params FloatKey[] keys)
        {
            var events = new PlayerEvents();
            foreach (var key in keys) events.Sizes.Add(key);

            var player = new PlayerGroup(16);
            var result = new NativeReference<PlayerFrameData>(PlayerFrameData.Default, Allocator.Temp);

            try
            {
                player.Add(events, new System.Collections.Generic.List<BH.SDK.Models.Events.Checkpoint>(), Framerate);

                var settings = SettingsGroup.CreateDefault();
                var job = new BuildPlayerJob
                {
                    Data = new FrameData(frame / (float)Framerate, F(frame), false, 1f, default),
                    Player = player,
                    Settings = settings,
                    FramePlayerData = result,
                };
                job.Execute();

                return result.Value.Size;
            }
            finally
            {
                player.Dispose();
                result.Dispose();
            }
        }

        private static FloatKey Key(int frame, float value) => new(new FloatValue(value), F(frame));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AnEmptyTrack_LeavesThePlayerAtItsOwnSize()
        {
            Assert.AreEqual(ValueRules.DefaultPlayerSize, Resolve(0), 1e-4f);
            Assert.AreEqual(ValueRules.DefaultPlayerSize, Resolve(600), 1e-4f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void OneKey_AppliesForTheWholeLevel()
        {
            Assert.AreEqual(2f, Resolve(0, Key(0, 2f)), 1e-4f);
            Assert.AreEqual(2f, Resolve(9999, Key(0, 2f)), 1e-4f);
        }

        // The floor is in the job, not a model rule: FloatKey is shared by every float track and a disk file
        // need not be valid.
        [TestCase(-1f)]
        [TestCase(-0.0001f)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ANegativeSize_IsClampedToTheFloorRatherThanMirroringThePlayer(float authored)
            => Assert.AreEqual(ValueRules.MinPlayerSize, Resolve(0, Key(0, authored)), 1e-4f);

        // Zero is a legitimate thing to author - a player that is still there, still controllable
        // and still hittable, at a point - so it must survive the clamp rather than be treated as
        // "unset" and pushed back to 1.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ZeroIsAuthorable_NotReadAsUnset()
            => Assert.AreEqual(0f, Resolve(0, Key(0, 0f)), 1e-4f);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TwoKeys_InterpolateBetweenThem()
        {
            var start = Resolve(0, Key(0, 1f), Key(60, 3f));
            var middle = Resolve(30, Key(0, 1f), Key(60, 3f));
            var end = Resolve(60, Key(0, 1f), Key(60, 3f));

            Assert.AreEqual(1f, start, 1e-3f);
            Assert.AreEqual(3f, end, 1e-3f);
            Assert.Greater(middle, start);
            Assert.Less(middle, end);
        }
    }
}
