using BH.Core.Models.States;
using BH.GamePlayer.Jobs;
using BH.GamePlayer.Models;
using BH.SDK.Models.Primitives;
using BH.Shared.Collections;
using BH.Shared.Transforms;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.GamePlayer.Tests
{
    // The single most valuable test around the two-pool split, and the reason is its failure mode:
    // a collision pass that keeps a plain [0, ShapeInstanceCount) loop covers the OPAQUE range only,
    // so every transparent object silently stops being collidable. No error, no log, no exception -
    // the player just walks through bullets. Nothing else in the suite reports that.
    //
    // The job is driven by calling Execute per index rather than scheduled, which is what an
    // EditMode test can do and is also exactly what the scheduler does: the partition lives in the
    // job's own guard, not in the schedule, so this covers the real decision.

    public class ShapeCollisionRangeTests
    {
        // Slot 0 is the only live opaque one, slots 1-2 are the gap between the pools, slot 3 is the
        // live transparent one. Every slot - the dead ones included - carries a real, hittable
        // object, so a pass that ignores the partition finds something it must not.
        private const int OpaqueEnd = 1;
        private const int TransparentBase = 3;
        private const int TransparentEnd = 4;

        private static readonly ObjectId OpaqueObject = new(10);
        private static readonly ObjectId GapObject = new(12);
        private static readonly ObjectId TransparentObject = new(13);

        private static readonly float2 OpaquePosition = new(0f, 0f);
        private static readonly float2 GapPosition = new(200f, 0f);
        private static readonly float2 TransparentPosition = new(300f, 0f);

        private sealed class Fixture
        {
            public NativeArray<ObjectId> Ids;
            public NativeArray<int> ShapeIndex2Index;
            public NativeArray<RectTransform2D> GlobalTransforms;
            public NativeArray<ShapeId> ColliderIds;
            public NativeArray<bool> GlobalActiveMasks;
            public NativeListedHashMap<ShapeId, TriangleShapeState> CompositeShapes;

            public void Dispose()
            {
                Ids.Dispose();
                ShapeIndex2Index.Dispose();
                GlobalTransforms.Dispose();
                ColliderIds.Dispose();
                GlobalActiveMasks.Dispose();
                CompositeShapes.Dispose();
            }
        }

        private static Fixture MakeFixture()
        {
            var fixture = new Fixture
            {
                Ids = new NativeArray<ObjectId>(4, Allocator.Temp),
                ShapeIndex2Index = new NativeArray<int>(4, Allocator.Temp),
                GlobalTransforms = new NativeArray<RectTransform2D>(4, Allocator.Temp),
                ColliderIds = new NativeArray<ShapeId>(4, Allocator.Temp),
                GlobalActiveMasks = new NativeArray<bool>(4, Allocator.Temp),
                CompositeShapes = new NativeListedHashMap<ShapeId, TriangleShapeState>(4, 8, Allocator.Temp),
            };

            fixture.Ids[0] = OpaqueObject;
            fixture.Ids[1] = new ObjectId(11);
            fixture.Ids[2] = GapObject;
            fixture.Ids[3] = TransparentObject;

            for (var index = 0; index < 4; index++)
            {
                fixture.ShapeIndex2Index[index] = index;
                fixture.ColliderIds[index] = ShapeId.Square.Fill;
                fixture.GlobalActiveMasks[index] = true;
            }

            fixture.GlobalTransforms[0] = MakeTransform(OpaquePosition);
            fixture.GlobalTransforms[1] = MakeTransform(new float2(100f, 0f));
            fixture.GlobalTransforms[2] = MakeTransform(GapPosition);
            fixture.GlobalTransforms[3] = MakeTransform(TransparentPosition);

            // One triangle straddling the local origin, so the object's own position is a hit.
            fixture.CompositeShapes.Add(ShapeId.Square.Fill,
                new TriangleShapeState(-0.5f, -0.5f, 0.5f, -0.5f, 0f, 0.5f));

            return fixture;
        }

        // Size far larger than the collider keeps the AABB pre-check out of the way regardless of
        // how anchors and pivot place the rect - the triangle test is what this is measuring.
        private static RectTransform2D MakeTransform(float2 position)
            => new(position, 0f, new float2(20f, 20f), new float2(1f, 1f));

        private static bool TryHit(Fixture fixture, ShapeIndexSpace space, float2 point, out ObjectId hit)
        {
            using var hitCounter = new NativeReference<int>(0, Allocator.Temp);
            using var result = new NativeReference<CollisionResult>(default, Allocator.Temp);

            var job = new CollisionPointShapeJob
            {
                PositionData = point,
                Ids = fixture.Ids,
                ShapeSpace = space,
                ShapeIndex2Index = fixture.ShapeIndex2Index,
                CompositeShapes = fixture.CompositeShapes,
                GlobalTransforms = fixture.GlobalTransforms,
                ColliderIds = fixture.ColliderIds,
                GlobalActiveMasks = fixture.GlobalActiveMasks,
                HitCounter = hitCounter,
                Result = result,
            };

            for (var index = 0; index < space.ScheduleCount; index++)
                job.Execute(index);

            hit = result.Value.ObjectId;
            return hitCounter.Value > 0;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void PointShape_OpaqueRange_IsCollidable()
        {
            var fixture = MakeFixture();
            var space = new ShapeIndexSpace(OpaqueEnd, TransparentBase, TransparentEnd);

            Assert.IsTrue(TryHit(fixture, space, OpaquePosition, out var hit));
            Assert.AreEqual(OpaqueObject, hit);

            fixture.Dispose();
        }

        // The regression this file exists for.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void PointShape_TransparentRange_IsCollidable()
        {
            var fixture = MakeFixture();
            var space = new ShapeIndexSpace(OpaqueEnd, TransparentBase, TransparentEnd);

            Assert.IsTrue(TryHit(fixture, space, TransparentPosition, out var hit),
                "a transparent object stopped being collidable - the pass covered the opaque range only");
            Assert.AreEqual(TransparentObject, hit);

            fixture.Dispose();
        }

        // The other half of the same guard: the slots between the pools hold no object this frame,
        // and stale data left in them must not answer a query.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void PointShape_GapBetweenPools_IsNotCollidable()
        {
            var fixture = MakeFixture();
            var space = new ShapeIndexSpace(OpaqueEnd, TransparentBase, TransparentEnd);

            Assert.IsFalse(TryHit(fixture, space, GapPosition, out _));

            fixture.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void PointShape_EmptyPartition_FindsNothing()
        {
            var fixture = MakeFixture();
            var space = new ShapeIndexSpace(0, TransparentBase, TransparentBase);

            Assert.IsFalse(TryHit(fixture, space, OpaquePosition, out _));

            fixture.Dispose();
        }

        // Active gates collision, not just rendering. The flag it replaced (Visible) gated drawing
        // only, so an object hidden in the editor went on killing the player with nothing on screen
        // to explain it - a failure mode with no error and no log, found only by being hit by
        // something invisible.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void PointShape_InactiveObject_IsNotCollidable()
        {
            var fixture = MakeFixture();
            var space = new ShapeIndexSpace(OpaqueEnd, TransparentBase, TransparentEnd);
            fixture.GlobalActiveMasks[0] = false;

            Assert.IsFalse(TryHit(fixture, space, OpaquePosition, out _));

            fixture.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void PointShape_InactiveObject_DoesNotShadowAnActiveOne()
        {
            var fixture = MakeFixture();
            var space = new ShapeIndexSpace(OpaqueEnd, TransparentBase, TransparentEnd);
            fixture.GlobalActiveMasks[0] = false;

            Assert.IsTrue(TryHit(fixture, space, TransparentPosition, out var hit));
            Assert.AreEqual(TransparentObject, hit);

            fixture.Dispose();
        }

        // A default-constructed ShapeIndexSpace reports NOTHING live, which is what made the
        // provider's missing assignment invisible: the pass scheduled over the full range, walked
        // every slot and reported no hit, exactly like a scene with nothing in it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void PointShape_DefaultIndexSpace_FindsNothingAtAll()
        {
            var fixture = MakeFixture();

            Assert.AreEqual(0, default(ShapeIndexSpace).ScheduleCount);
            Assert.IsFalse(TryHit(fixture, default, OpaquePosition, out _));

            fixture.Dispose();
        }
    }
}
