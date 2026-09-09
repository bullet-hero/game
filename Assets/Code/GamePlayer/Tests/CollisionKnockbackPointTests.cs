using BH.Core.Models.States;
using BH.GamePlayer.Jobs;
using BH.GamePlayer.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Transforms;
using BH.Shared.Collections;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.GamePlayer.Tests
{
    // THE FIELD IS A DIRECTION IN DISGUISE. Every consumer of CollisionResult.CollisionPoint
    // subtracts it from the avatar's own position to get "away from what hit me", so the only
    // property worth pinning is that the subtraction has something left in it. It used not to:
    // TriangleUtils.GetClosestPointOnTriangle returns the query point ITSELF for anything inside
    // the triangle, which is the whole interior of every collider rather than a corner case, and an
    // avatar that got deep into a shape was therefore handed a zero-length direction and never
    // shoved. CollisionCircleShapeJob resolves that to the object's own centre now.
    //
    // Written against the JOB rather than against AvatarController, because the job is where the
    // transform is - the controller only ever sees the resolved point, and Services.Shared could not
    // reproduce the geometry that produced it.

    /// <summary> That a hit always carries a direction to be shoved along, from inside a collider as
    /// well as from its edge. </summary>
    public class CollisionKnockbackPointTests
    {
        private static readonly ObjectId Id = new(1);

        // A 10x10 square centred where the caller puts it, in the local [-0.5, 0.5] box every baked
        // shape lives in.
        private static RectTransform2D Square(float2 center) => new(center, 0f, 0f,
            new float2(10f, 10f), new float2(1f, 1f),
            new float2(0.5f, 0.5f), new float2(0.5f, 0.5f), new float2(0.5f, 0.5f));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CircleDeepInsideAShape_IsShovedAwayFromItsCentre()
        {
            var center = new float2(5f, 5f);
            var avatar = new float2(7f, 6f);

            Assert.IsTrue(Hit(Square(center), avatar, 0.5f, out var result));

            var direction = avatar - result.CollisionPoint;

            Assert.AreEqual(center.x, result.CollisionPoint.x, 1e-4f,
                "a hit taken from inside the collider must report the object's own centre");
            Assert.AreEqual(center.y, result.CollisionPoint.y, 1e-4f,
                "a hit taken from inside the collider must report the object's own centre");
            Assert.Greater(math.length(direction), 1e-3f,
                "the knockback direction must survive the subtraction - a zero one moves nothing");
            Assert.Greater(math.dot(math.normalize(direction), math.normalize(avatar - center)), 0.99f,
                "the shove must point away from the centre, not along the shape");
        }

        // The other half of the same contract, and the case that always worked: outside the shape
        // the contact point is the real one, so the direction is the outward normal-ish vector the
        // narrowphase found rather than anything this fix invented.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CircleGrazingAShapeFromOutside_KeepsTheRealContactPoint()
        {
            var center = new float2(5f, 5f);
            var avatar = new float2(10.4f, 5f);

            Assert.IsTrue(Hit(Square(center), avatar, 0.5f, out var result));

            var direction = avatar - result.CollisionPoint;

            Assert.AreEqual(10f, result.CollisionPoint.x, 1e-4f,
                "the contact point on the edge is what an outside hit reports");
            Assert.Greater(math.length(direction), 1e-3f);
            Assert.Greater(direction.x, 0f, "the shove must push the avatar further out, not back in");
        }

        // THE ONE RESIDUAL, STATED RATHER THAN HIDDEN. An avatar sitting exactly on the object's own
        // centre has no "away" left, and it stays unshoved: inventing a direction here means drawing
        // randomness on a path the bot corpus replays, which the project forbids (root CLAUDE.md,
        // "Randomness is addressed, not drawn"). The damage window, the effect and the lost life all
        // still happen - only the shove has nowhere to take the avatar.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CircleExactlyOnTheCentre_StillHasNoDirection()
        {
            var center = new float2(5f, 5f);

            Assert.IsTrue(Hit(Square(center), center, 0.5f, out var result));

            Assert.AreEqual(0f, math.length(center - result.CollisionPoint), 1e-4f);
        }

        private static bool Hit(RectTransform2D transform, float2 position, float radius,
            out CollisionResult result)
        {
            var ids = new NativeArray<ObjectId>(1, Allocator.Temp);
            var shapeIndex2Index = new NativeArray<int>(1, Allocator.Temp);
            var transforms = new NativeArray<RectTransform2D>(1, Allocator.Temp);
            var colliderIds = new NativeArray<ShapeId>(1, Allocator.Temp);
            var activeMasks = new NativeArray<bool>(1, Allocator.Temp);
            var composite = new NativeListedHashMap<ShapeId, TriangleShapeState>(4, 8, Allocator.Temp);
            var hitCounter = new NativeReference<int>(0, Allocator.Temp);
            var resultRef = new NativeReference<CollisionResult>(default, Allocator.Temp);

            try
            {
                ids[0] = Id;
                shapeIndex2Index[0] = 0;
                transforms[0] = transform;
                colliderIds[0] = ShapeId.Square.Fill;
                activeMasks[0] = true;

                composite.AddRange(ShapeId.Square.Fill, new[]
                {
                    new TriangleShapeState(new float2(-0.5f, -0.5f), new float2(0.5f, -0.5f), new float2(0.5f, 0.5f)),
                    new TriangleShapeState(new float2(-0.5f, -0.5f), new float2(0.5f, 0.5f), new float2(-0.5f, 0.5f)),
                }, 2);

                var job = new CollisionCircleShapeJob
                {
                    CircleData = new CircleCollisionData(position, radius),
                    Ids = ids,
                    ShapeSpace = new ShapeIndexSpace(1, 1, 1),
                    ShapeIndex2Index = shapeIndex2Index,
                    CompositeShapes = composite,
                    GlobalTransforms = transforms,
                    GlobalActiveMasks = activeMasks,
                    ColliderIds = colliderIds,
                    HitCounter = hitCounter,
                    Result = resultRef,
                };
                job.Execute(0);

                result = resultRef.Value;
                return hitCounter.Value > 0;
            }
            finally
            {
                ids.Dispose();
                shapeIndex2Index.Dispose();
                transforms.Dispose();
                colliderIds.Dispose();
                activeMasks.Dispose();
                composite.Dispose();
                hitCounter.Dispose();
                resultRef.Dispose();
            }
        }
    }
}
