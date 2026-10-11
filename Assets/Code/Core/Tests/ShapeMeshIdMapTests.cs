using System;
using BH.Core.Services.Registries;
using BH.SDK.Models.Primitives;
using NUnit.Framework;

namespace BH.Core.Tests
{
    // The registry's own constructor needs a live EntitiesGraphicsSystem, so its id map is tested alone.

    public class ShapeMeshIdMapTests
    {
        private static readonly ShapeId A = new(new Guid("00000000-0000-0000-0000-00000000000a"));
        private static readonly ShapeId B = new(new Guid("00000000-0000-0000-0000-00000000000b"));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryGetShapeId_AnswersTheReverseOfTryGetMeshId()
        {
            var map = new ShapeMeshRegistry.MeshIdMap(4);
            map.Set(A, 7);
            map.Set(B, 9);

            Assert.IsTrue(map.TryGetShapeId(7, out var a));
            Assert.AreEqual(A, a);
            Assert.IsTrue(map.TryGetShapeId(9, out var b));
            Assert.AreEqual(B, b);
            Assert.IsFalse(map.TryGetShapeId(8, out _), "an id never handed out");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Remove_AndClear_DropTheReverseSideToo()
        {
            var map = new ShapeMeshRegistry.MeshIdMap(4);
            map.Set(A, 7);
            map.Set(B, 9);

            Assert.IsTrue(map.Remove(A, out var removed));
            Assert.AreEqual(7, removed);
            Assert.IsFalse(map.TryGetShapeId(7, out _));
            Assert.IsFalse(map.Remove(A, out _), "already gone");

            map.Clear();
            Assert.IsFalse(map.TryGetShapeId(9, out _));
            Assert.IsFalse(map.Contains(B));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Set_OverAnExistingShape_ForgetsItsOldMeshId()
        {
            var map = new ShapeMeshRegistry.MeshIdMap(4);
            map.Set(A, 7);
            map.Set(A, 8);

            Assert.IsFalse(map.TryGetShapeId(7, out _));
            Assert.IsTrue(map.TryGetShapeId(8, out var a));
            Assert.AreEqual(A, a);
            Assert.IsTrue(map.TryGetMeshId(A, out var meshId));
            Assert.AreEqual(8, meshId);
        }

        // One Mesh registered twice comes back under one id: removing its first owner must not orphan it.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SharedMeshId_PassesToTheRemainingShape()
        {
            var map = new ShapeMeshRegistry.MeshIdMap(4);
            map.Set(A, 7);
            map.Set(B, 7);

            Assert.IsTrue(map.TryGetShapeId(7, out var first));
            Assert.AreEqual(A, first, "the first registered keeps it");

            map.Remove(A, out _);
            Assert.IsTrue(map.TryGetShapeId(7, out var next));
            Assert.AreEqual(B, next);

            map.Remove(B, out _);
            Assert.IsFalse(map.TryGetShapeId(7, out _));
        }
    }
}
