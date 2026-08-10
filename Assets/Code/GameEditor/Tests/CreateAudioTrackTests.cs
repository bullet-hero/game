using System.Collections.Generic;
using BH.GameEditor.Operations.Audio;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using NUnit.Framework;

namespace BH.GameEditor.Tests
{
    // AudioLayer is a flat absolute lane with a hard [MinAudioLayer, MaxAudioLayer] range, unlike
    // RectObject.Layer (parent-relative and effectively unbounded, see CreateObjectOperationTests) -
    // so the two halves of FindFreeAudioLayer are what needs pinning: the empty-lane pass behaving
    // exactly like FindFirstFreeLayer, and the "everything is taken" fallback never leaving the range.
    public class CreateAudioTrackTests
    {
        private const int LaneCount = AudioRules.MaxAudioLayer - AudioRules.MinAudioLayer + 1;

        private static AudioLevel Level(params (int layer, int start, int duration)[] tracks)
        {
            var audio = new AudioLevel();
            for (var i = 0; i < tracks.Length; i++)
            {
                var (layer, start, duration) = tracks[i];
                var track = new LevelTrack
                {
                    AudioId = new AudioId(i + 1),
                    Span = new FrameSpan(start, duration),
                    AudioLayer = layer,
                };
                audio.Tracks.Add(track.AudioId, track);
            }
            return audio;
        }

        private static AudioLevel FullLevel(params (int layer, int start, int duration)[] extra)
        {
            var audio = new AudioLevel();
            var id = 1;
            for (var layer = AudioRules.MinAudioLayer; layer <= AudioRules.MaxAudioLayer; layer++)
            {
                // Parked far past anything the tests ask about, so a lane counts as occupied
                // without contributing overlap - that is the case the fallback has to rank.
                audio.Tracks.Add(new AudioId(id), new LevelTrack
                {
                    AudioId = new AudioId(id),
                    Span = new FrameSpan(100_000, 10),
                    AudioLayer = layer,
                });
                id++;
            }
            foreach (var (layer, start, duration) in extra)
            {
                audio.Tracks.Add(new AudioId(id), new LevelTrack
                {
                    AudioId = new AudioId(id),
                    Span = new FrameSpan(start, duration),
                    AudioLayer = layer,
                });
                id++;
            }
            return audio;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EmptyLevel_TakesRequestedLayer()
        {
            var layer = OpLevelCreateAudioTrack.FindFreeAudioLayer(
                new AudioLevel(), new FrameSpan(0, 60), AudioRules.MinAudioLayer);

            Assert.AreEqual(AudioRules.MinAudioLayer, layer);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void OccupiedLanes_TakesFirstEmptyOne()
        {
            var audio = Level((0, 0, 60), (1, 500, 60), (2, 0, 10));

            var layer = OpLevelCreateAudioTrack.FindFreeAudioLayer(
                audio, new FrameSpan(0, 60), AudioRules.MinAudioLayer);

            // Lane 1's track doesn't overlap at all, but the empty-lane pass ignores frames
            // exactly like FindFirstFreeLayer does - an untouched lane still wins.
            Assert.AreEqual(3, layer);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SearchWraps_WhenRequestedLayerIsTheLastOne()
        {
            var audio = Level((AudioRules.MaxAudioLayer, 0, 60));

            var layer = OpLevelCreateAudioTrack.FindFreeAudioLayer(
                audio, new FrameSpan(0, 60), AudioRules.MaxAudioLayer);

            Assert.AreEqual(AudioRules.MinAudioLayer, layer);
        }

        [TestCase(-50)]
        [TestCase(AudioRules.MaxAudioLayer + 50)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void OutOfRangeRequest_IsClampedIntoTheLegalRange(int requestedLayer)
        {
            var layer = OpLevelCreateAudioTrack.FindFreeAudioLayer(
                new AudioLevel(), new FrameSpan(0, 60), requestedLayer);

            Assert.GreaterOrEqual(layer, AudioRules.MinAudioLayer);
            Assert.LessOrEqual(layer, AudioRules.MaxAudioLayer);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EveryLaneTaken_PicksTheLeastOverlappingOne()
        {
            // Every lane occupied far away, plus a real collision on every lane except 7 - which
            // is therefore the only one with zero overlapping frames.
            var extra = new (int, int, int)[LaneCount - 1];
            var write = 0;
            for (var lane = AudioRules.MinAudioLayer; lane <= AudioRules.MaxAudioLayer; lane++)
            {
                if (lane == 7) continue;
                extra[write++] = (lane, 0, 60);
            }

            var layer = OpLevelCreateAudioTrack.FindFreeAudioLayer(
                FullLevel(extra), new FrameSpan(0, 60), AudioRules.MinAudioLayer);

            Assert.AreEqual(7, layer);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EveryLaneOverlaps_PicksTheSmallestOverlap()
        {
            // Lane 4 overlaps the new [0, 60) span by 10 frames, every other lane by all 60.
            var extra = new (int, int, int)[LaneCount];
            var write = 0;
            for (var lane = AudioRules.MinAudioLayer; lane <= AudioRules.MaxAudioLayer; lane++)
                extra[write++] = lane == 4 ? (lane, 50, 30) : (lane, 0, 60);

            var layer = OpLevelCreateAudioTrack.FindFreeAudioLayer(
                FullLevel(extra), new FrameSpan(0, 60), AudioRules.MinAudioLayer);

            Assert.AreEqual(4, layer);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EqualOverlap_PrefersTheLaneWithFewerTracks()
        {
            // Two frames of overlap on every lane; lane 9 carries one colliding track, the rest
            // carry two - the count is what separates them.
            var extra = new List<(int, int, int)>();
            for (var lane = AudioRules.MinAudioLayer; lane <= AudioRules.MaxAudioLayer; lane++)
            {
                if (lane == 9)
                {
                    extra.Add((lane, 0, 2));
                    continue;
                }
                extra.Add((lane, 0, 1));
                extra.Add((lane, 1, 1));
            }

            var layer = OpLevelCreateAudioTrack.FindFreeAudioLayer(
                FullLevel(extra.ToArray()), new FrameSpan(0, 60), AudioRules.MinAudioLayer);

            Assert.AreEqual(9, layer);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void OutOfRangeStoredLane_IsIgnoredRatherThanCrashing()
        {
            var audio = Level((AudioRules.MaxAudioLayer + 100, 0, 60), (AudioRules.MinAudioLayer, 0, 60));

            var layer = OpLevelCreateAudioTrack.FindFreeAudioLayer(
                audio, new FrameSpan(0, 60), AudioRules.MinAudioLayer);

            Assert.AreEqual(AudioRules.MinAudioLayer + 1, layer);
        }
    }
}
