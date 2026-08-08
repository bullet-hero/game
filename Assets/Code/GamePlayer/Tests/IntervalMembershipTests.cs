using BH.Core.Models.Groups;
using BH.SDK.Models.Primitives;
using NUnit.Framework;
using Unity.Collections;
using vertoker.UnityIntervalTree.Native;

namespace BH.GamePlayer.Tests
{
    // The regression the whole FrameSpan change exists for. Playback decides who is alive on a frame
    // purely by querying Frame2Id, and that tree matches on [From, To] with BOTH ends included - so
    // when a lifetime was an inclusive [start, end] pair, two objects authored back to back both
    // answered the frame they shared. On screen they looked perfectly abutted; on that one frame the
    // old one had not disappeared yet.
    //
    // IdsGroup is now the only place that converts a half-open span into that inclusive interval
    // (via FrameSpan.LastFrame), which is exactly why this test goes through IdsGroup rather than
    // through the tree directly.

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

        // A root object may legally run to the very end of the level, and its last playable frame is
        // the one below the timeline's own length - the level's end is a boundary, not a frame.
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
