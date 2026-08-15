using System.Collections.Generic;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Utils;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    // The Keyframe tab shows every track the selection touches at once, so the split is what decides
    // which foldouts appear - and the trap it has to avoid is KeyId.Id meaning a different thing in
    // each domain (an ObjectId, an AudioId, or nothing), which is exactly what a shared bucket would
    // lose.
    public class KeySelectionGroupingTests
    {
        private static (Dictionary<KeyTrack, List<KeyId>> objects,
            Dictionary<KeyTrack, List<KeyId>> audio,
            Dictionary<KeyTrack, List<int>> events) Split(params KeyId[] keys)
        {
            var objects = new Dictionary<KeyTrack, List<KeyId>>();
            var audio = new Dictionary<KeyTrack, List<KeyId>>();
            var events = new Dictionary<KeyTrack, List<int>>();

            KeySelectionGrouping.Split(keys, objects, audio, events);
            return (objects, audio, events);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Split_KeepsTheThreeDomainsApart()
        {
            var (objects, audio, events) = Split(
                new KeyId(new ObjectId(1), KeyTrack.Position, 10),
                new KeyId(new AudioId(1), KeyTrack.Volume, 10),
                KeyId.Event((int)KeyTrack.Marker, 10));

            Assert.AreEqual(1, objects[KeyTrack.Position].Count);
            Assert.AreEqual(1, audio[KeyTrack.Volume].Count);
            Assert.AreEqual(1, events[KeyTrack.Marker].Count);
        }

        // The numerically identical Id in two domains is the whole reason the buckets are separate:
        // object 1 and audio track 1 are not the same owner.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Split_SameNumericId_InTwoDomains_DoesNotMerge()
        {
            var (objects, audio, _) = Split(
                new KeyId(new ObjectId(7), KeyTrack.Position, 3),
                new KeyId(new AudioId(7), KeyTrack.Volume, 3));

            Assert.AreEqual(1, objects[KeyTrack.Position].Count);
            Assert.AreEqual(1, audio[KeyTrack.Volume].Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Split_SeveralObjects_OnOneTrack_ShareOneBucket()
        {
            var (objects, _, _) = Split(
                new KeyId(new ObjectId(1), KeyTrack.Position, 4),
                new KeyId(new ObjectId(2), KeyTrack.Position, 9),
                new KeyId(new ObjectId(3), KeyTrack.Position, 12));

            Assert.AreEqual(3, objects[KeyTrack.Position].Count);
            Assert.AreEqual(1, KeySelectionGrouping.CountNonEmpty(objects));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Split_DifferentTracks_GetSeparateBuckets()
        {
            var (objects, _, _) = Split(
                new KeyId(new ObjectId(1), KeyTrack.Position, 4),
                new KeyId(new ObjectId(1), KeyTrack.Rotation, 4));

            Assert.AreEqual(2, KeySelectionGrouping.CountNonEmpty(objects));
        }

        // Reused across rebinds, so a bucket that emptied has to come back empty rather than keep
        // what the previous selection put in it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Split_ClearsBucketsFromThePreviousCall()
        {
            var objects = new Dictionary<KeyTrack, List<KeyId>>();
            var audio = new Dictionary<KeyTrack, List<KeyId>>();
            var events = new Dictionary<KeyTrack, List<int>>();

            KeySelectionGrouping.Split(new[] { new KeyId(new ObjectId(1), KeyTrack.Position, 4) },
                objects, audio, events);
            KeySelectionGrouping.Split(new[] { new KeyId(new ObjectId(1), KeyTrack.Rotation, 4) },
                objects, audio, events);

            Assert.AreEqual(0, objects[KeyTrack.Position].Count);
            Assert.AreEqual(1, objects[KeyTrack.Rotation].Count);
            Assert.AreEqual(1, KeySelectionGrouping.CountNonEmpty(objects));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Split_EmptySelection_LeavesEveryBucketEmpty()
        {
            var (objects, audio, events) = Split();

            Assert.AreEqual(0, KeySelectionGrouping.CountNonEmpty(objects));
            Assert.AreEqual(0, KeySelectionGrouping.CountNonEmpty(audio));
            Assert.AreEqual(0, KeySelectionGrouping.CountNonEmpty(events));
        }
    }
}
