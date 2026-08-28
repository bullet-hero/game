using BH.Core.Models.Groups;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using NUnit.Framework;
using Unity.Mathematics;

namespace BH.Core.Tests
{
    // An inframe object's hitbox used to be hardcoded to Null. It is the caller's answer now, so
    // what is pinned here is that the group stores exactly what it was handed and derives nothing.

    public class ShapeInstancesGroupColliderTests
    {
        private static readonly TextureResourceId Texture = new(-1);

        private static ShapeInstancesGroup MakeGroup() => new(8, 32, 8, 8);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void AddInframe_StoresTheColliderItWasHanded()
        {
            using var group = MakeGroup();
            var single = new ObjectId(-10);
            var matrix = new ObjectId(-11);

            group.AddInframe(single, ShapeId.Square.Fill, ShapeId.Circle.Fill, Texture, new float4(1f));
            group.AddInframe(matrix, ShapeId.Square.Fill, ShapeId.Circle.Fill, Texture, new float4x4(1f));

            Assert.AreEqual(ShapeId.Circle.Fill, group.Colliders[single]);
            Assert.AreEqual(ShapeId.Circle.Fill, group.Colliders[matrix]);
        }

        // The drawn shape and the hitbox are allowed to disagree completely - a telegraph beam that
        // is drawn but harmless is ordinary content, and neither id may be derived from the other.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void AddInframe_NullCollider_LeavesTheDrawnShapeAlone()
        {
            using var group = MakeGroup();
            var objectId = new ObjectId(-10);

            group.AddInframe(objectId, ShapeId.Square.Fill, ShapeId.Null, Texture, new float4(1f));

            Assert.AreEqual(ShapeId.Square.Fill, group.Shapes[objectId]);
            Assert.IsFalse(group.Colliders[objectId].IsEnabled());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SetInframeCollider_RepointsTheHitboxOnly()
        {
            using var group = MakeGroup();
            var objectId = new ObjectId(-10);
            group.AddInframe(objectId, ShapeId.Square.Fill, ShapeId.Null, Texture, new float4(1f));

            group.SetInframeCollider(objectId, ShapeId.Triangle.Fill);

            Assert.AreEqual(ShapeId.Triangle.Fill, group.Colliders[objectId]);
            Assert.AreEqual(ShapeId.Square.Fill, group.Shapes[objectId]);
        }

        // Same contract SetInframeShape carries: update what exists, invent nothing.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SetInframeCollider_UnknownObject_AddsNothing()
        {
            using var group = MakeGroup();

            group.SetInframeCollider(new ObjectId(-10), ShapeId.Triangle.Fill);

            Assert.AreEqual(0, group.Colliders.Count);
        }
    }
}
