using System.Collections.Generic;
using BH.Core.Models.States;
using BH.GamePlayer.Jobs;
using BH.GamePlayer.Models;
using BH.SDK;
using BH.SDK.Models.Primitives;
using BH.Shared;
using BH.Shared.Collections;
using BH.SDK.Transforms;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.GamePlayer.Tests
{
    // The editor's picker, driven the way ShapeCollisionRangeTests drives the collision passes:
    // Execute per index rather than scheduled, which is what an EditMode test can do and is also
    // exactly what the scheduler does - every decision lives in the job's own body.
    //
    // What is pinned here is the three-way rule and the fact that each branch fails SILENTLY. An
    // inactive object picked out of a click hands the author something they cannot see on screen; a
    // shape picked by its whole rect steals clicks meant for whatever sits behind its padding; and
    // an object with no geometry at all that is NOT picked by its rect simply cannot be selected,
    // which reads as the click not registering rather than as a rule.

    public class PickObjectsTests
    {
        // A half of the unit square, cut along the anti-diagonal: (-0.25, -0.25) is inside it and
        // (0.25, 0.25) is outside while staying well within the rect that contains it. That gap is
        // where every geometry assert below lives.
        private static readonly ShapeId LowerHalf = ShapeId.Square.Fill;
        private static readonly float2 InsideGeometry = new(-0.25f, -0.25f);
        private static readonly float2 InsidePaddingOnly = new(0.25f, 0.25f);

        // Enabled, registered nowhere - what a level referencing a shape it no longer carries reads
        // back as. Nothing is drawn for it either, so it has to count as "no geometry".
        private static readonly ShapeId Dangling = ShapeId.Square.T2;

        private sealed class Fixture
        {
            public NativeArray<ObjectId> Ids;
            public NativeArray<RectTransform2D> Transforms;
            public NativeArray<bool> ActiveMasks;
            public NativeArray<PickResult> Results;

            public NativeHashMap<ObjectId, ShapeId> ShapeIds;
            public NativeHashMap<ObjectId, ShapeId> ColliderIds;
            public NativeListedHashMap<ShapeId, TriangleShapeState> CompositeShapes;

            // Created empty rather than left default: an uncreated NativeHashMap throws the moment
            // the job reads it under safety checks, and "no effect has bounds" is the ordinary case
            // every other test here runs in.
            public NativeHashMap<ObjectId, AABB2D> EffectBounds;

            /// <summary> Turns index's object into a ShapeObject - the presence of a Shapes entry is
            /// what the job reads as "this one has a silhouette to answer with". </summary>
            public void MakeShape(int index, ShapeId shapeId, ShapeId colliderId)
            {
                ShapeIds[Ids[index]] = shapeId;
                ColliderIds[Ids[index]] = colliderId;
            }

            /// <summary> Answers for index's object by a box instead of by its rect - the presence of
            /// an entry is what the job reads as "this one is an effect the pool could locate". </summary>
            public void MakeEffect(int index, float2 min, float2 max)
                => EffectBounds[Ids[index]] = new AABB2D(min, max);

            public void Dispose()
            {
                Ids.Dispose();
                Transforms.Dispose();
                ActiveMasks.Dispose();
                Results.Dispose();
                ShapeIds.Dispose();
                ColliderIds.Dispose();
                CompositeShapes.Dispose();
                EffectBounds.Dispose();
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

                ShapeIds = new NativeHashMap<ObjectId, ShapeId>(count, Allocator.Temp),
                ColliderIds = new NativeHashMap<ObjectId, ShapeId>(count, Allocator.Temp),
                CompositeShapes = new NativeListedHashMap<ShapeId, TriangleShapeState>(4, 8, Allocator.Temp),
                EffectBounds = new NativeHashMap<ObjectId, AABB2D>(count, Allocator.Temp),
            };

            for (var i = 0; i < count; i++)
            {
                fixture.Ids[i] = new ObjectId(10 + i);
                fixture.Transforms[i] = Square(float2.zero, i);
                fixture.ActiveMasks[i] = true;
            }

            fixture.CompositeShapes.Add(LowerHalf,
                new TriangleShapeState(-0.5f, -0.5f, 0.5f, -0.5f, -0.5f, 0.5f));

            return fixture;
        }

        private static int Pick(Fixture fixture, float2 point, bool pickInvisibleAABB = false)
        {
            using var countRef = new NativeReference<int>(0, Allocator.Temp);

            var job = new PickObjectsJob
            {
                PositionData = point,
                PickInvisibleAABB = pickInvisibleAABB,
                Ids = fixture.Ids,
                GlobalTransforms = fixture.Transforms,
                GlobalActiveMasks = fixture.ActiveMasks,
                ShapeIds = fixture.ShapeIds,
                ColliderIds = fixture.ColliderIds,
                CompositeShapes = fixture.CompositeShapes,
                EffectBounds = fixture.EffectBounds,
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

        // Nothing here is a ShapeObject, so nothing carries a silhouette and the rect is the object.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_ReturnsEveryObjectWhoseRectContainsThePoint()
        {
            var fixture = MakeFixture(3);
            try
            {
                Assert.AreEqual(3, Pick(fixture, InsidePaddingOnly));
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

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_AShape_AnswersWithItsOwnGeometryAndNotItsPadding()
        {
            var fixture = MakeFixture(1);
            try
            {
                fixture.MakeShape(0, LowerHalf, ShapeId.Null);

                Assert.AreEqual(1, Pick(fixture, InsideGeometry));
                Assert.AreEqual(0, Pick(fixture, InsidePaddingOnly), "the padding belongs to whatever is behind it");
            }
            finally { fixture.Dispose(); }
        }

        // The two ids are independent (see ShapeObject in the SDK): a beam drawn but harmless and an
        // invisible wall are both ordinary content, and either one answers a click on its own.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_AShape_AnswersWithItsColliderToo()
        {
            var fixture = MakeFixture(1);
            try
            {
                fixture.MakeShape(0, ShapeId.Null, LowerHalf);

                Assert.AreEqual(1, Pick(fixture, InsideGeometry), "an invisible wall is still clickable");
                Assert.AreEqual(0, Pick(fixture, InsidePaddingOnly));
            }
            finally { fixture.Dispose(); }
        }

        // Neither id resolves to a triangle - one Null, one pointing at a shape the level does not
        // carry. Nothing is drawn for such an object, so the rect is all it has to be clicked by.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_AShapeWithNoGeometryAtAll_FallsBackToItsRect()
        {
            var fixture = MakeFixture(2);
            try
            {
                fixture.MakeShape(0, ShapeId.Null, ShapeId.Null);
                fixture.MakeShape(1, Dangling, ShapeId.Null);

                Assert.AreEqual(2, Pick(fixture, InsidePaddingOnly));
            }
            finally { fixture.Dispose(); }
        }

        // The author's own preference (GameEditorSettings.Selection.PickInvisibleAABB): the padding back, for
        // everything, tested before any geometry is looked at.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_WithPickInvisibleAABB_TakesTheWholeRectAgain()
        {
            var fixture = MakeFixture(1);
            try
            {
                fixture.MakeShape(0, LowerHalf, ShapeId.Null);

                Assert.AreEqual(0, Pick(fixture, InsidePaddingOnly));
                Assert.AreEqual(1, Pick(fixture, InsidePaddingOnly, pickInvisibleAABB: true));
            }
            finally { fixture.Dispose(); }
        }

        // The rect is still the broadphase, and for a shape it is also still the outer bound: the
        // geometry is fitted to its own bounding box, so nothing of it can lie outside the rect the
        // rotation grew.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_WithoutGeometry_IsAxisAlignedBoundsOnly()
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

        // The effect branch, which is the one rule here that is not a function of the level: the box
        // comes from the live pool and REPLACES the rect rather than widening it. All three cases
        // matter - an effect with no rect at all is unreachable without it, an effect whose particles
        // have drifted off its rect must be clicked where they are and not where it sits, and one the
        // pool could not answer for must fall back rather than be picked out of a stale box.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_AnEffectWithNoRect_IsPickedByItsParticleBounds()
        {
            var fixture = MakeFixture(1);
            try
            {
                fixture.Transforms[0] = new RectTransform2D(float2.zero, 0f, defaults.rotation,
                    float2.zero, defaults.scale, defaults.anchor_min, defaults.anchor_max, defaults.pivot);

                Assert.AreEqual(0, Pick(fixture, new float2(2f, 2f)), "a zero rect is not a target");

                fixture.MakeEffect(0, new float2(1f, 1f), new float2(3f, 3f));

                Assert.AreEqual(1, Pick(fixture, new float2(2f, 2f)));
                Assert.AreEqual(0, Pick(fixture, new float2(0f, 0f)),
                    "the box replaces the rect - the object's own position is not a target either");
            }
            finally { fixture.Dispose(); }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Pick_WithNoBoundsEntry_FallsBackToTheRect()
        {
            var fixture = MakeFixture(1);
            try
            {
                // The unit square the fixture builds, and an empty bounds map - which is every
                // object that is not an effect, and every effect the pool could not locate.
                Assert.AreEqual(1, Pick(fixture, new float2(0.25f, 0.25f)));
            }
            finally { fixture.Dispose(); }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_AnEffectWithBounds_IgnoresItsOwnSilhouette()
        {
            var fixture = MakeFixture(1);
            try
            {
                // A shape entry AND a bounds entry: bounds win, and the geometry is never walked -
                // particles have no silhouette, so the padding rule cannot apply to them.
                fixture.MakeShape(0, LowerHalf, LowerHalf);
                fixture.MakeEffect(0, new float2(-0.5f, -0.5f), new float2(0.5f, 0.5f));

                Assert.AreEqual(1, Pick(fixture, InsidePaddingOnly),
                    "inside the box, outside the triangle - a shape would have been rejected here");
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
