using System.Collections.Generic;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Models;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    public class KeyIdTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void IsEventKey_TrueOnlyForNullObjectId()
        {
            var objectKey = new KeyId(new ObjectId(5), (int)KeyTrack.Position, 10);
            var eventKey = KeyId.Event((int)KeyTrack.Position, 10);

            Assert.IsFalse(objectKey.IsEventKey);
            Assert.IsTrue(eventKey.IsEventKey);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Equals_ComparesObjectIdTrackAndFrame()
        {
            var a = new KeyId(new ObjectId(1), 2, 3);
            var b = new KeyId(new ObjectId(1), 2, 3);
            var differentFrame = new KeyId(new ObjectId(1), 2, 4);
            var differentTrack = new KeyId(new ObjectId(1), 5, 3);
            var differentObject = new KeyId(new ObjectId(9), 2, 3);

            Assert.AreEqual(a, b);
            Assert.IsTrue(a == b);
            Assert.AreNotEqual(a, differentFrame);
            Assert.AreNotEqual(a, differentTrack);
            Assert.AreNotEqual(a, differentObject);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void HashSet_DeduplicatesEqualKeys()
        {
            var set = new HashSet<KeyId>
            {
                new(new ObjectId(1), 2, 3),
                new(new ObjectId(1), 2, 3),
                new(new ObjectId(1), 2, 4),
            };

            Assert.AreEqual(2, set.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void KeyTrackCtor_MatchesIntCtor()
        {
            var byInt = new KeyId(new ObjectId(1), (int)KeyTrack.Rotation, 7);
            var byTrack = new KeyId(new ObjectId(1), KeyTrack.Rotation, 7);

            Assert.AreEqual(byInt, byTrack);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void IsAudioKey_TrueOnlyForNonNullAudioId()
        {
            var audioKey = new KeyId(new AudioId(3), (int)KeyTrack.Volume, 10);
            var objectKey = new KeyId(new ObjectId(5), (int)KeyTrack.Position, 10);
            var eventKey = KeyId.Event((int)KeyTrack.Position, 10);

            Assert.IsTrue(audioKey.IsAudioKey);
            Assert.IsFalse(objectKey.IsAudioKey);
            Assert.IsFalse(eventKey.IsAudioKey);

            Assert.IsFalse(audioKey.IsEventKey);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Equals_DistinguishesObjectAndAudioKeysWithSameTrackAndFrame()
        {
            // ObjectId(1) and AudioId(1) both have .value == 1 - Equals must not conflate them.
            var objectKey = new KeyId(new ObjectId(1), 2, 3);
            var audioKey = new KeyId(new AudioId(1), 2, 3);

            Assert.AreNotEqual(objectKey, audioKey);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Type_MatchesTheConstructorUsed()
        {
            var objectKey = new KeyId(new ObjectId(1), 0, 0);
            var audioKey = new KeyId(new AudioId(1), 0, 0);
            var eventKey = KeyId.Event(0, 0);

            Assert.AreEqual(KeyIdType.Object, objectKey.Type);
            Assert.AreEqual(KeyIdType.Audio, audioKey.Type);
            Assert.AreEqual(KeyIdType.Event, eventKey.Type);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AsObjectId_AsAudioId_RoundTripTheOriginalId()
        {
            var objectKey = new KeyId(new ObjectId(7), 0, 0);
            var audioKey = new KeyId(new AudioId(9), 0, 0);

            Assert.AreEqual(new ObjectId(7), objectKey.AsObjectId);
            Assert.AreEqual(new AudioId(9), audioKey.AsAudioId);
        }
    }
}
