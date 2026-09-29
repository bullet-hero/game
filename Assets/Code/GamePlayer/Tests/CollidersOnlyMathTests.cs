using System;
using BH.Core.Models.Groups;
using BH.GamePlayer.Models;
using BH.GamePlayer.Utils;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using NUnit.Framework;
using Unity.Mathematics;

namespace BH.GamePlayer.Tests
{
    /// <summary> CollidersOnlyMath - the fill colour, the collider mesh, the material that must agree
    /// with the pool, and the capacity move that keeps the first frame from overflowing. </summary>
    public class CollidersOnlyMathTests
    {
        private const float Epsilon = 1e-6f;
        private const int TransparentNullMaterial = 11;
        private const int OpaqueNullMaterial = 22;

        private static ShapeInstancesGroup MakeGroup()
        {
            var group = new ShapeInstancesGroup(8, 32, 8, 8);
            group.ResourceId2MaterialId.Add(TextureResourceId.Null, TransparentNullMaterial);
            group.ResourceId2MaterialIdOpaque.Add(TextureResourceId.Null, OpaqueNullMaterial);
            return group;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ResolveFill_WithAlpha_KeepsItAboveTheFloor()
        {
            Assert.AreEqual(0.6f, CollidersOnlyMath.ResolveFill(new float4(1f, 0f, 0f, 0.6f), true).w, Epsilon);
            Assert.AreEqual(CollidersOnlyMath.MinAlpha,
                CollidersOnlyMath.ResolveFill(new float4(1f, 0f, 0f, 0f), true).w, Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ResolveFill_WithoutAlpha_IsOpaque()
        {
            var fill = CollidersOnlyMath.ResolveFill(new float4(0.2f, 0.4f, 0.8f, 0.3f), false);

            Assert.AreEqual(1f, fill.w, Epsilon);
            Assert.AreEqual(0.2f, fill.x, Epsilon);
            Assert.AreEqual(0.4f, fill.y, Epsilon);
            Assert.AreEqual(0.8f, fill.z, Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetColliderMeshId_NullCollider_IsNotDrawn()
        {
            using var group = MakeGroup();

            Assert.AreEqual(0, CollidersOnlyMath.GetColliderMeshId(group, ShapeId.Null));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetColliderMeshId_KnownCollider_UsesItsMesh()
        {
            using var group = MakeGroup();
            var collider = new ShapeId(Guid.NewGuid());
            group.ShapeId2MeshId.Add(collider, 7);

            Assert.AreEqual(7, CollidersOnlyMath.GetColliderMeshId(group, collider));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetMaterialId_Forced_IsTransparentEvenForAnOpaqueVerdict()
        {
            using var group = MakeGroup();
            var objectId = new ObjectId(1);
            group.Shaders.Add(objectId, true);

            Assert.AreEqual(TransparentNullMaterial, CollidersOnlyMath.GetMaterialId(group, objectId, true));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetMaterialId_NotForced_FollowsTheVerdict()
        {
            using var group = MakeGroup();
            var objectId = new ObjectId(1);
            group.Shaders.Add(objectId, true);

            Assert.AreEqual(OpaqueNullMaterial, CollidersOnlyMath.GetMaterialId(group, objectId, false));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ForForcedTransparency_MovesTheOpaqueShareIntoTransparent()
        {
            var requested = new FrameCapacities(100, 10, 5, 3, 2, 1);

            var result = CollidersOnlyMath.ForForcedTransparency(requested);

            Assert.AreEqual(new FrameCapacities(100, 10, 15, 3, 2, 1), result);
        }
    }
}