using System.Diagnostics;
using BH.Core.Models.Groups;
using BH.SDK.Models.Primitives;
using NUnit.Framework;
using Unity.Collections;
using vertoker.UnityIntervalTree.Native;

namespace BH.Core.Tests
{
    // CLOSING A LEVEL, WHICH USED TO BE QUADRATIC. LevelStateBuilder.RemoveObjects walked every
    // object and called IdsGroup.RemoveDefault on it, and the interval tree behind that answers a
    // removal by scanning every interval it holds - so a level of N objects cost O(N^2) to close.
    // Measured before the fix: 2000 objects 252 ms, 8000 objects 4088 ms, i.e. four times the
    // objects for sixteen times the wait. A level swap on a heavy level read as a frozen editor.
    //
    // Locked with an ABSOLUTE budget rather than a ratio: at a linear cost both ends of a ratio sit
    // in the noise, while the quadratic path misses this budget by two orders of magnitude on any
    // machine that can open the editor at all.

    [TestFixture]
    public class IdsGroupTeardownTests
    {
        private const int Capacity = 65536;

        private static IdsGroup Build(int count)
        {
            var ids = new IdsGroup(Capacity, 64, 8);
            for (var i = 1; i <= count; i++)
                ids.AddDefault(new ObjectId(i), new ObjectId(0), new FrameSpan(i % 1000, 10));
            ids.RebuildObjects();
            return ids;
        }

        private static void Teardown(ref IdsGroup ids, int count)
        {
            for (var i = 1; i <= count; i++)
                ids.RemoveDefaultKeepSpan(new ObjectId(i));
            ids.ClearSpans();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Teardown_OfHeavyLevel_StaysWellUnderAFrameBudget()
        {
            const int count = 20000;
            var ids = Build(count);

            var watch = Stopwatch.StartNew();
            Teardown(ref ids, count);
            watch.Stop();

            var elapsed = watch.Elapsed.TotalMilliseconds;
            ids.Dispose();

            TestContext.WriteLine($"[teardown] {count} objects: {elapsed:0.0} ms");
            Assert.Less(elapsed, 250d,
                "closing a level must not scale with the square of its object count");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Teardown_DropsEverySpan()
        {
            const int count = 64;
            var ids = Build(count);

            Teardown(ref ids, count);
            ids.RebuildObjects();

            var results = new NativeList<ObjectId>(count, Allocator.Temp);
            for (var frame = 0; frame < 32; frame++)
                ids.Frame2Id.Query(frame, ref results);

            Assert.AreEqual(0, results.Length, "no level object may survive its level being closed");
            Assert.AreEqual(0, ids.Id2ParentId.Count, "the hierarchy must be unlinked too");

            results.Dispose();
            ids.Dispose();
        }

        // The one thing the wholesale ClearSpans could have broken: the editor's own objects outlive
        // the level they were shown over. They are safe because AddInframe never writes a span - so
        // this pins the reason rather than the result.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Teardown_LeavesInframeObjectsAlone()
        {
            const int count = 64;
            var ids = Build(count);

            var gizmo = new ObjectId(-7);
            ids.AddInframe(gizmo, new ObjectId(0));

            Teardown(ref ids, count);

            Assert.IsTrue(ids.InframeIds.Contains(gizmo), "an inframe object is not the level's to close");
            Assert.IsTrue(ids.Id2ParentId.ContainsKey(gizmo), "and it keeps its place in the hierarchy");

            ids.Dispose();
        }
    }
}