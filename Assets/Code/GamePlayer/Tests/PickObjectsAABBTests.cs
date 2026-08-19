using System.Collections.Generic;
using BH.GamePlayer.Jobs;
using BH.GamePlayer.Models;
using BH.SDK.Models.Primitives;
using BH.Shared;
using BH.Shared.Transforms;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.GamePlayer.Tests
{
    // The editor's picker, driven the way ShapeCollisionRangeTests drives the collision passes:
    // Execute per index rather than scheduled, which is what an EditMode test can do and is also
    // exactly what the scheduler does - every decision lives in the job's own body.
    //
    // Two of its properties are worth pinning because both fail SILENTLY. An inactive object picked
    // out of a click hands the author something they cannot see on screen; and a picker that grew a
    // triangle test would start refusing clicks inside the hole of a ring, which reads as the click
    // not registering rather than as a deliberate rule.

    public class PickObjectsAABBTests
    {
        private sealed class Fixture
        {
            public NativeArray<ObjectId> Ids;
            public NativeArray<RectTransform2D> Transforms;
            public NativeArray<bool> ActiveMasks;
            public NativeArray<PickResult> Results;

            public void Dispose()
            {
                Ids.Dispose();
                Transforms.Dispose();
                ActiveMasks.Dispose();
                Results.Dispose();
            }
        }

        // A unit square at the origin, one world unit across, so a point at (0.25, 0.25) is inside
        // its rect and (2, 2) is outside whatever else changes.
        private static RectTransform2D Square(float2 position, float layer)
            => new(position, layer, defaults.rotation, new float2(1f, 1f), defaults.scale,
                defaults.anchor_min, defaults.anchor_max, defaults.pivot);

        private static Fixture MakeFixture(int count)
        {
            var fixture = new Fixture
            {
                Ids = new NativeArray<ObjectId>(count, Allocator.Temp),
                Transforms = new NativeArray<RectTransform2D>(count, Allocator.Temp),
                ActiveMasks = new NativeArray<bool>(count, Allocator.Temp),
                Results = new NativeArray<PickResult>(count, Allocator.Temp),
            };

            for (var i = 0; i < count; i++)
            {
                fixture.Ids[i] = new ObjectId(10 + i);
                fixture.Transforms[i] = Square(float2.zero, i);
                fixture.ActiveMasks[i] = true;
            }

            return fixture;
        }

        private static int Pick(Fixture fixture, float2 point)
        {
            using var countRef = new NativeReference<int>(0, Allocator.Temp);

            var job = new PickObjectsAABBJob
            {
                PositionData = point,
                Ids = fixture.Ids,
                GlobalTransforms = fixture.Transforms,
                GlobalActiveMasks = fixture.ActiveMasks,
                Results = fixture.Results,
                ResultsCount = countRef,
            };

            for (var index = 0; index < fixture.Ids.Length; index++)
                job.Execute(index);

            return math.min(countRef.Value, fixture.Results.Length);
        }

        private static List<int> IdsOf(Fixture fixture, int count)
        {
            var ids = new List<int>(count);
            for (var i = 0; i < count; i++) ids.Add(fixture.Results[i].ObjectId.value);
            return ids;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_ReturnsEveryObjectWhoseRectContainsThePoint()
        {
            var fixture = MakeFixture(3);
            try
            {
                Assert.AreEqual(3, Pick(fixture, new float2(0.25f, 0.25f)));
                Assert.AreEqual(0, Pick(fixture, new float2(5f, 5f)));
            }
            finally { fixture.Dispose(); }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_AnInactiveObject_IsNotPickable()
        {
            var fixture = MakeFixture(3);
            try
            {
                fixture.ActiveMasks[1] = false;

                var count = Pick(fixture, float2.zero);
                var ids = IdsOf(fixture, count);

                Assert.AreEqual(2, count);
                CollectionAssert.DoesNotContain(ids, 11);
            }
            finally { fixture.Dispose(); }
        }

        // Inframe ids are the editor's own overlays - the selection border, the gizmo handles, the
        // grid, the collider fills. Picking one would select a thing the author cannot edit.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_InframeObjects_AreNotPickable()
        {
            var fixture = MakeFixture(2);
            try
            {
                fixture.Ids[0] = ObjectId.MaxInframe;

                var count = Pick(fixture, float2.zero);

                Assert.AreEqual(1, count);
                Assert.AreEqual(11, fixture.Results[0].ObjectId.value);
            }
            finally { fixture.Dispose(); }
        }

        // The rect and nothing but the rect: an object rotated 45 degrees still answers for its own
        // axis-aligned bounds, which is what every handle on screen is drawn around.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_IsAxisAlignedBoundsOnly()
        {
            var fixture = MakeFixture(1);
            try
            {
                fixture.Transforms[0] = new RectTransform2D(float2.zero, 0f, math.radians(45f),
                    new float2(1f, 1f), defaults.scale, defaults.anchor_min, defaults.anchor_max, defaults.pivot);

                // Outside the rotated square itself (its half-diagonal reaches ~0.707 along the
                // axes, ~0.5 along the diagonals) but inside the bounds the rotation grew.
                Assert.AreEqual(1, Pick(fixture, new float2(0.6f, 0.6f)));
            }
            finally { fixture.Dispose(); }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Sort_OrdersFrontToBackAndBreaksTiesOnTheId()
        {
            // Not `using var`: a using declaration is read-only, and NativeArray's indexer setter
            // is an ordinary member of a struct - writing through one is a compile error.
            var results = new NativeArray<PickResult>(4, Allocator.Temp);
            try
            {
                results[0] = new PickResult(new ObjectId(30), 1f);
                results[1] = new PickResult(new ObjectId(10), 5f);
                results[2] = new PickResult(new ObjectId(20), 1f);
                results[3] = new PickResult(new ObjectId(40), 3f);

                results.Sort(new PickResult.FrontToBackComparer());

                Assert.AreEqual(10, results[0].ObjectId.value, "layer 5 is nearest");
                Assert.AreEqual(40, results[1].ObjectId.value);
                Assert.AreEqual(20, results[2].ObjectId.value, "equal layers order by id, every time");
                Assert.AreEqual(30, results[3].ObjectId.value);
            }
            finally { results.Dispose(); }
        }
    }
}
