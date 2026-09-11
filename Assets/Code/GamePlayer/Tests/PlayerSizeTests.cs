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
    // PlayerEvents.Sizes is a MULTIPLIER of whatever size the avatar already is - the avatar's own
    // scale is a device and skin setting, so an absolute size authored in a level would fight it.
    // That makes the empty track the interesting case: it has to resolve to 1 rather than to 0, or
    // every level written before the track existed loses its player.
    //
    // Run through the job rather than against the math helper, because what has to hold is that
    // BuildPlayerJob puts the resolved number where AvatarController reads it - the whole feature is
    // that one value arriving at one field every frame.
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

        // The floor is enforced in the job rather than by a rule on the model: FloatKey is shared by
        // every float track in the format, so a rule on its value would bind all of them - and a
        // level read off a disk somebody else wrote is under no obligation to be valid. A negative
        // scale mirrors the avatar and inverts the radius its collision is derived from.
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
