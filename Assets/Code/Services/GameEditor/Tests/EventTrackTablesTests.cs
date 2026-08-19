using System;
using System.Linq;
using BH.SDK.Models.Game;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Utils;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    // One level-global track is spread over four tables that know nothing about each other -
    // EventTracks.AllTracks (what a copy walks), EventTracks.Get (how it is reached),
    // LevelKeyOperationTypes (add/remove/move) and LevelKeyValueOperationTypes (edit) - plus the
    // lanes in EventsTimelineView. A track added to some of them and not the rest compiles, shows a
    // lane, and then throws ArgumentOutOfRangeException the first time the author touches a key on
    // it, which is why these tables are pinned together rather than one at a time.
    //
    // The timeline's own lane list is deliberately NOT asserted here: it is private to a view that
    // cannot be built in EditMode, and its lane order is a layout decision, not a correctness one.
    public class EventTrackTablesTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryTrackInAllTracks_IsReachableAndHasBothOperations()
        {
            var game = new GameEvents();
            var camera = new CameraEvents();
            var post = new PostProcessingEvents();
            var player = new PlayerEvents();

            foreach (var track in EventTracks.AllTracks)
            {
                Assert.IsTrue(EventTracks.Get(track, game, camera, post, player).IsValid,
                    $"{track} is listed in AllTracks but Get() does not resolve it");

                Assert.DoesNotThrow(() => LevelKeyOperationTypes.GetStructural(track),
                    $"{track} has no structural operation");
                Assert.DoesNotThrow(() => LevelKeyValueOperationTypes.GetValue(track),
                    $"{track} has no value operation");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AllTracks_ListsEachTrackOnce()
        {
            var duplicates = EventTracks.AllTracks
                .GroupBy(track => track)
                .Where(group => group.Count() > 1)
                .Select(group => group.Key.ToString())
                .ToArray();

            Assert.IsEmpty(duplicates, $"duplicated: {string.Join(", ", duplicates)}");
        }

        // The PlayerEvents tracks are the newest of the five aggregates and the ones most recently
        // extended (Sizes, then Speeds), so the aggregate is walked by name here rather than trusted
        // to whoever edits AllTracks next.
        [TestCase(KeyTrack.PlayerVisible)]
        [TestCase(KeyTrack.PlayerControl)]
        [TestCase(KeyTrack.PlayerCollision)]
        [TestCase(KeyTrack.PlayerSize)]
        [TestCase(KeyTrack.PlayerSpeed)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EveryPlayerTrack_IsListed(KeyTrack track)
            => Assert.Contains(track, EventTracks.AllTracks);

        // A track that reaches the wrong list is invisible to every test above: both halves resolve,
        // both operations exist, and the author's edit lands on somebody else's keyframes.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void PlayerSizeAndSpeed_ReachTheirOwnLists()
        {
            var game = new GameEvents();
            var camera = new CameraEvents();
            var post = new PostProcessingEvents();
            var player = new PlayerEvents();

            player.Sizes.Add(new SDK.Models.Keyframes.FloatKey(new SDK.Models.Values.FloatValue(2f), 10));
            player.Speeds.Add(new SDK.Models.Keyframes.FloatKey(new SDK.Models.Values.FloatValue(3f), 20));

            var size = EventTracks.Get(KeyTrack.PlayerSize, game, camera, post, player);
            var speed = EventTracks.Get(KeyTrack.PlayerSpeed, game, camera, post, player);

            Assert.AreEqual(1, size.Count);
            Assert.AreEqual(1, speed.Count);
            Assert.AreEqual(10, size.At(0).Frame);
            Assert.AreEqual(20, speed.At(0).Frame);
            Assert.IsNotNull(size.Find(10));
            Assert.IsNull(size.Find(20), "the size track must not see the speed track's keyframe");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AnObjectTrack_IsNotAnEventTrack()
        {
            Assert.IsFalse(EventTracks.Get(KeyTrack.Position, new GameEvents(), new CameraEvents(),
                new PostProcessingEvents(), new PlayerEvents()).IsValid);

            Assert.Throws<ArgumentOutOfRangeException>(
                () => LevelKeyOperationTypes.GetStructural(KeyTrack.Position));
        }
    }
}
