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
    // An inframe object with a hitbox is a level object as far as collision is concerned, and this
    // pins that nothing on the way filters one out by its id - the ONLY thing that ever kept the
    // editor's overlays and the avatar out of collision was their ColliderId being Null.

    public class InframeColliderTests
    {
        private static readonly ObjectId Inframe = new(ObjectId.MaxInframeValue - 1);

        private static RectTransform2D MakeUnitSquare() => new(float2.zero, 0f, 0f,
            new float2(10f, 10f), new float2(1f, 1f),
            new float2(0.5f, 0.5f), new float2(0.5f, 0.5f), new float2(0.5f, 0.5f));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void InframeObject_WithCollider_IsHit()
        {
            var collided = Hit(Inframe, ShapeId.Square.Fill, out var result);

            Assert.IsTrue(collided, "an inframe object carrying a collider must be hit like any other");
            Assert.AreEqual(Inframe, result.ObjectId, "the hit must be attributed to the inframe id");
        }

        // The other half, and the one that guards every overlay in the project: a Null collider is
        // what "this is decoration" means, and it must stay untouchable.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void InframeObject_WithNullCollider_IsNotHit()
        {
            var collided = Hit(Inframe, ShapeId.Null, out _);

            Assert.IsFalse(collided, "an inframe object with no collider must never register");
        }

        private static bool Hit(ObjectId objectId, ShapeId colliderId, out CollisionResult result)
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
                ids[0] = objectId;
                shapeIndex2Index[0] = 0;
                transforms[0] = MakeUnitSquare();
                colliderIds[0] = colliderId;
                activeMasks[0] = true;

                // Two triangles spanning the unit square, in the local [-0.5, 0.5] box every baked
                // shape lives in - the geometry itself is not what these cases are about.
                composite.AddRange(ShapeId.Square.Fill, new[]
                {
                    new TriangleShapeState(new float2(-0.5f, -0.5f), new float2(0.5f, -0.5f), new float2(0.5f, 0.5f)),
                    new TriangleShapeState(new float2(-0.5f, -0.5f), new float2(0.5f, 0.5f), new float2(-0.5f, 0.5f)),
                }, 2);

                var job = new CollisionCircleShapeJob
                {
                    CircleData = new CircleCollisionData(float2.zero, 1f),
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
