using BH.Shared.Extensions;
using NUnit.Framework;
using UnityEngine;

namespace BH.Shared.Tests
{
    public class UnityValuesExtensionsTests
    {
        private const float Epsilon = 1e-4f;

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Random_WithExplicitT_AtZero_ReturnsMinCorner()
        {
            var rect = new Rect(10f, 20f, 4f, 8f); // xMin=10, xMax=14, yMin=20, yMax=28
            var point = rect.Random(0f, 0f);

            Assert.AreEqual(10f, point.x, Epsilon);
            Assert.AreEqual(20f, point.y, Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Random_WithExplicitT_AtOne_ReturnsMaxCorner()
        {
            var rect = new Rect(10f, 20f, 4f, 8f);
            var point = rect.Random(1f, 1f);

            Assert.AreEqual(14f, point.x, Epsilon);
            Assert.AreEqual(28f, point.y, Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Random_WithExplicitT_Halfway_ReturnsCenter()
        {
            var rect = new Rect(0f, 0f, 10f, 20f);
            var point = rect.Random(0.5f, 0.5f);

            Assert.AreEqual(5f, point.x, Epsilon);
            Assert.AreEqual(10f, point.y, Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Random_SweptInterpolants_AlwaysStayWithinRectBounds()
        {
            var rect = new Rect(-5f, -5f, 10f, 10f);

            for (var i = 0; i < 50; i++)
            {
                var t = i / 49f;
                var point = rect.Random(t, 1f - t);
                Assert.GreaterOrEqual(point.x, rect.xMin);
                Assert.LessOrEqual(point.x, rect.xMax);
                Assert.GreaterOrEqual(point.y, rect.yMin);
                Assert.LessOrEqual(point.y, rect.yMax);
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Unlerp_MinCorner_ReturnsZero()
        {
            var rect = new Rect(10f, 20f, 4f, 8f);
            var t = rect.Unlerp(new Vector2(10f, 20f));

            Assert.AreEqual(0f, t.x, Epsilon);
            Assert.AreEqual(0f, t.y, Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Unlerp_MaxCorner_ReturnsOne()
        {
            var rect = new Rect(10f, 20f, 4f, 8f);
            var t = rect.Unlerp(new Vector2(14f, 28f));

            Assert.AreEqual(1f, t.x, Epsilon);
            Assert.AreEqual(1f, t.y, Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Unlerp_IsInverseOfRandomWithExplicitT()
        {
            var rect = new Rect(3f, -2f, 12f, 6f);
            var point = rect.Random(0.3f, 0.7f);
            var t = rect.Unlerp(point);

            Assert.AreEqual(0.3f, t.x, Epsilon);
            Assert.AreEqual(0.7f, t.y, Epsilon);
        }
    }
}
