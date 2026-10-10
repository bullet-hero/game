using System.Diagnostics;
using BH.Core.Models.Groups;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using NUnit.Framework;
using Unity.Collections;

namespace BH.Core.Tests
{
    // Teardown of a heavy level must be linear (absolute 1000 ms budget; measurements in
    // Docs/Issues/LOADING_VOLCANO_HANDOFF.md). It drives the REAL LevelStateBuilder.RemoveObjects, never a
    // hand-written copy of the loop: a copy stayed green through a release that still scanned per object.

    [TestFixture]
    public class IdsGroupTeardownTests
    {
        // PRODUCTION-SHAPED: NativeFlattenedList reserves lists * elements in its constructor and the
        // capacity is per SUB-list, so a level-sized pair asks 68 GB per map. These are ResourceSettings
        // values.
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