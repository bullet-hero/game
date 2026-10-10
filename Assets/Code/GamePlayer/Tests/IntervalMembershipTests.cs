using BH.Core.Models.Groups;
using BH.SDK.Models.Primitives;
using NUnit.Framework;
using Unity.Collections;

namespace BH.GamePlayer.Tests
{
    // Frame2Id matches on [From, To] with BOTH ends included, so the half-open FrameSpan is converted in
    // IdsGroup (LastFrame): two objects authored back to back must not both answer the frame they share.

    public class IntervalMembershipTests
    {
        private static bool IsAliveAt(ref IdsGroup ids, int frame, ObjectId objectId)
        {
            var results = new NativeList<ObjectId>(8, Allocator.Temp);
            ids.Frame2Id.Query(frame, ref results);

            var found = false;
            foreach (var id in results)
                if (id.Equals(objectId)) found = true;

            results.Dispose();
            return found;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AdjacentSpans_AreNeverAliveOnTheSameFrame()
        {
            var ids = new IdsGroup(8, 4, 4);
            var first = new ObjectId(1);
            var second = new ObjectId(2);

            ids.AddDefault(first, ObjectId.Null, FrameSpan.FromBounds(10, 25));
            ids.AddDefault(second, ObjectId.Null, FrameSpan.FromBounds(25, 40));
            ids.RebuildObjects();

            Assert.IsTrue(IsAliveAt(ref ids, 24, first), "the first object still owns its last frame");
            Assert.IsFalse(IsAliveAt(ref ids, 25, first), "and is gone on the frame it hands over");
            Assert.IsTrue(IsAliveAt(ref ids, 25, second), "which is the second object's first");
            Assert.IsFalse(IsAliveAt(ref ids, 40, second));

            ids.Dispose();
        }

        // A root object may legally run to the very end of the level, and its last playable frame IS
        // the timeline's own length - the level's end boundary is one past that, not a frame.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SpanEndingOnTheTimelineLength_LivesThroughItsLastFrame()
        {
            const int frameDuration = 60;

            var ids = new IdsGroup(8, 4, 4);
            var tail = new ObjectId(1);

            ids.AddDefault(tail, ObjectId.Null, FrameSpan.FromBounds(45, frameDuration));
            ids.RebuildObjects();

            Assert.IsTrue(IsAliveAt(ref ids, frameDuration - 1, tail));
            Assert.IsFalse(IsAliveAt(ref ids, frameDuration, tail));

            ids.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SingleFrameSpan_IsAliveOnExactlyOneFrame()
        {
            var ids = new IdsGroup(8, 4, 4);
            var blip = new ObjectId(1);

            ids.AddDefault(blip, ObjectId.Null, new FrameSpan(30, 1));
            ids.RebuildObjects();

            Assert.IsFalse(IsAliveAt(ref ids, 29, blip));
            Assert.IsTrue(IsAliveAt(ref ids, 30, blip));
            Assert.IsFalse(IsAliveAt(ref ids, 31, blip));

            ids.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void UpdateSpan_MovesAnAlreadyAddedObject()
        {
            var ids = new IdsGroup(8, 4, 4);
            var moved = new ObjectId(1);

            ids.AddDefault(moved, ObjectId.Null, FrameSpan.FromBounds(0, 10));
            ids.UpdateSpan(moved, FrameSpan.FromBounds(100, 110));
            ids.RebuildObjects();

            Assert.IsFalse(IsAliveAt(ref ids, 5, moved));
            Assert.IsTrue(IsAliveAt(ref ids, 105, moved));

            ids.Dispose();
        }
    }
}
