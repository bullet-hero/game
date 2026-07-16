using System.Collections.Generic;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Models;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    public class KeyIdTests
    {
        [Test]
        public void IsEventKey_TrueOnlyForNullObjectId()
        {
            var objectKey = new KeyId(new ObjectId(5), (int)KeyTrack.Position, 10);
            var eventKey = KeyId.Event((int)KeyTrack.Position, 10);

            Assert.IsFalse(objectKey.IsEventKey);
            Assert.IsTrue(eventKey.IsEventKey);
        }

        [Test]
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
        public void KeyTrackCtor_MatchesIntCtor()
        {
            var byInt = new KeyId(new ObjectId(1), (int)KeyTrack.Rotation, 7);
            var byTrack = new KeyId(new ObjectId(1), KeyTrack.Rotation, 7);

            Assert.AreEqual(byInt, byTrack);
        }
    }
}
