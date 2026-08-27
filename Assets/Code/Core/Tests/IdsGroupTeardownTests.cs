using System.Diagnostics;
using BH.Core.Models.Groups;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Objects;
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
    //
    // The budget is 1000 ms against 216 ms measured, and the gap is margin rather than slack. The
    // fixed path is linear but not cheap - 20000 objects means 280k removals across the fourteen
    // maps a RectObject occupies, each under the Editor's collection safety checks, plus one
    // NativeListedHashMap.Defragment per map per 30% of keys retired - so ~10 us an object is what
    // this costs on the machine it was written on and a slower one must not read as a regression.
    // The quadratic path took tens of SECONDS at this size, so nothing about that margin blunts it.
    //
    // THESE TESTS DRIVE LevelStateBuilder.RemoveObjects, NOT A HAND-WRITTEN COPY OF IT, and that is
    // the whole point of the fixture rather than a detail of it. The first version called
    // IdsGroup.RemoveDefaultKeepSpan/ClearSpans directly - i.e. it asserted what the teardown was
    // MEANT to do - and stayed green through a release in which the production loop still paid the
    // per-object tree scan: the commit that split RemoveObjectInstance out of RemoveObject left the
    // trailing Ids.RemoveDefault inside the extracted body, so volcano (19341 objects) took as long
    // to close as it took to open. A test that reimplements the loop it guards cannot see that, so
    // this one holds the real builder and only the two groups that loop actually touches.

    [TestFixture]
    public class IdsGroupTeardownTests
    {
        // PRODUCTION-SHAPED, AND THE SECOND NUMBER IS NOT A TOTAL. NativeFlattenedList reserves
        // listsCapacity * elementCapacity elements in its CONSTRUCTOR and elementCapacity is the
        // reserve for ONE sub-list, so RectInstancesGroup's seven keyframe maps multiply the pair
        // seven times over - passing a level-sized number for both asks for 68 GB per map and takes
        // the Editor down before a single assert runs. These are ResourceSettings.asset's own
        // values; the groups grow into what the test adds, exactly as a real level makes them.
        private const int InstancesCapacity = 1000;
        private const int KeysCapacity = 4;
        private const int Framerate = 60;

        // Null dependencies are safe and deliberate: RemoveObjects reads nothing off the builder, only
        // off the LevelState handed to it. Constructing the real graph would drag registries and
        // Addressables into an EditMode test for no assertion's sake.
        private static LevelStateBuilder Builder() => new(null, null, null, null);

        // Only Instances and Ids are populated, because a RectObject is the one type whose removal
        // path touches nothing else (see LevelStateBuilder.RemoveObjectInstance' default branch) -
        // and the span bookkeeping under test is the same for every type.
        private static LevelState Build(int count)
        {
            var state = default(LevelState);
            state.Ids = new IdsGroup(InstancesCapacity, 64, 8);
            state.Instances = new RectInstancesGroup(InstancesCapacity, KeysCapacity);

            for (var i = 1; i <= count; i++)
            {
                var objectId = new ObjectId(i);
                var span = new FrameSpan(i % 1000, 10);

                var obj = new RectObject { ObjectId = objectId, ParentObjectId = ObjectId.Null, Span = span };
                state.Instances.AddDefault(obj, ObjectType.RectObject, Framerate);
                state.Ids.AddDefault(objectId, ObjectId.Null, span);
            }

            state.Ids.RebuildObjects();
            return state;
        }

        private static void Dispose(ref LevelState state)
        {
            state.Instances.Dispose();
            state.Ids.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Teardown_OfHeavyLevel_StaysWellUnderAFrameBudget()
        {
            const int count = 20000;
            var state = Build(count);

            var watch = Stopwatch.StartNew();
            Builder().RemoveObjects(ref state);
            watch.Stop();

            var elapsed = watch.Elapsed.TotalMilliseconds;
            Dispose(ref state);

            TestContext.WriteLine($"[teardown] {count} objects: {elapsed:0.0} ms");
            Assert.Less(elapsed, 1000d,
                "closing a level must not scale with the square of its object count");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Teardown_DropsEverySpan()
        {
            const int count = 64;
            var state = Build(count);

            Builder().RemoveObjects(ref state);
            state.Ids.RebuildObjects();

            var results = new NativeList<ObjectId>(count, Allocator.Temp);
            for (var frame = 0; frame < 32; frame++)
                state.Ids.Frame2Id.Query(frame, ref results);

            Assert.AreEqual(0, results.Length, "no level object may survive its level being closed");
            Assert.AreEqual(0, state.Ids.Id2ParentId.Count, "the hierarchy must be unlinked too");
            Assert.AreEqual(0, state.Instances.Instances.Count, "and so must its instance data");

            results.Dispose();
            Dispose(ref state);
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
            var state = Build(count);

            var gizmo = new ObjectId(-7);
            state.Ids.AddInframe(gizmo, ObjectId.Null);

            Builder().RemoveObjects(ref state);

            Assert.IsTrue(state.Ids.InframeIds.Contains(gizmo), "an inframe object is not the level's to close");
            Assert.IsTrue(state.Ids.Id2ParentId.ContainsKey(gizmo), "and it keeps its place in the hierarchy");

            Dispose(ref state);
        }
    }
}