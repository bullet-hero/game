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
    // PlayerEvents.Speeds is a MULTIPLIER of every speed the avatar has - walking, dashing and the
    // knockback a hit gives it - so the empty track has to resolve to 1 for the same reason Sizes
    // does: a level written before the track existed must play at the speed it always did.
    //
    // Run through the job rather than against the math helper, because what has to hold is that
    // BuildPlayerJob puts the resolved number where AvatarController reads it. What the avatar then
    // DOES with it (the size/speed product) is AvatarController.GetSpeedScale's own test, in
    // Services.Shared - the two halves are deliberately separable.
    public class PlayerSpeedTests
    {
        private const int Framerate = 60;

        // Frames are given as OFFSETS from the timeline's (or the span's) first frame - F puts
        // one on the timeline - so these tests pin what the code DOES rather than where the
        // timeline starts. See BH.SDK.Tests.FrameOriginTests for the origin itself.
        private static int F(int offset) => FrameRules.MinFrame + offset;

        private static float Resolve(int frame, params FloatKey[] keys)
        {
            var events = new PlayerEvents();
            foreach (var key in keys) events.Speeds.Add(key);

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

                return result.Value.Speed;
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
        public void AnEmptyTrack_LeavesThePlayerAtItsOwnSpeed()
        {
            Assert.AreEqual(ValueRules.DefaultPlayerSpeed, Resolve(0), 1e-4f);
            Assert.AreEqual(ValueRules.DefaultPlayerSpeed, Resolve(600), 1e-4f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void OneKey_AppliesForTheWholeLevel()
        {
            Assert.AreEqual(0.25f, Resolve(0, Key(0, 0.25f)), 1e-4f);
            Assert.AreEqual(0.25f, Resolve(9999, Key(0, 0.25f)), 1e-4f);
        }

        // A negative multiplier would send the avatar backwards out of its own input - the direction
        // belongs to the player, and no track of this format is allowed to flip it. Clamped in the
        // job rather than by a rule on FloatKey, which every float track in the format shares.
        [TestCase(-1f)]
        [TestCase(-0.0001f)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ANegativeSpeed_IsClampedToTheFloorRatherThanReversingThePlayer(float authored)
            => Assert.AreEqual(ValueRules.MinPlayerSpeed, Resolve(0, Key(0, authored)), 1e-4f);

        // Zero is authorable and means frozen in place while the level keeps running - the same thing
        // the Controls track says in its own way, so it must survive the clamp rather than be read as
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

        // The two tracks are resolved off the same PlayerGroup in one job, and both are floats hashed
        // against the same global random source - a copy-paste that pointed Speed at Player.Sizes
        // would pass every test above on its own.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SizeAndSpeed_AreIndependentTracks()
        {
            var events = new PlayerEvents();
            events.Sizes.Add(Key(0, 4f));
            events.Speeds.Add(Key(0, 0.5f));

            var player = new PlayerGroup(16);
            var result = new NativeReference<PlayerFrameData>(PlayerFrameData.Default, Allocator.Temp);

            try
            {
                player.Add(events, new System.Collections.Generic.List<BH.SDK.Models.Events.Checkpoint>(), Framerate);

                var job = new BuildPlayerJob
                {
                    Data = new FrameData(0f, 0, false, 1f, default),
                    Player = player,
                    Settings = SettingsGroup.CreateDefault(),
                    FramePlayerData = result,
                };
                job.Execute();

                Assert.AreEqual(4f, result.Value.Size, 1e-4f);
                Assert.AreEqual(0.5f, result.Value.Speed, 1e-4f);
            }
            finally
            {
                player.Dispose();
                result.Dispose();
            }
        }
    }
}
