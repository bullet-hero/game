using BH.GamePlayer.Models;
using NUnit.Framework;
using Unity.Mathematics;

namespace BH.GamePlayer.Tests
{
    // The broadphase's own value type. Every collision and picking job asks it the same two
    // questions - does this box contain a point, does it overlap that box - and both answers are
    // INCLUSIVE on the boundary here. That choice is what makes a bullet exactly touching the
    // avatar's box a hit rather than a miss, and it is the kind of thing an "optimization" flips
    // without anything visibly breaking.

    public class AABB2DTests
    {
        private const float Tolerance = 1e-5f;

        private static AABB2D Unit => new(new float2(-1f, -1f), new float2(1f, 1f));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CreateFromCentreAndExtents_TakesFullExtents()
        {
            var box = AABB2D.CreateFromCenterAndExtents(new float2(1f, 1f), new float2(2f, 4f));

            Assert.AreEqual(0f, box.Min.x, Tolerance);
            Assert.AreEqual(-1f, box.Min.y, Tolerance);
            Assert.AreEqual(2f, box.Max.x, Tolerance);
            Assert.AreEqual(3f, box.Max.y, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ExtentsCentreAndHalfExtents_AgreeWithEachOther()
        {
            var box = new AABB2D(new float2(-2f, 0f), new float2(4f, 6f));

            Assert.AreEqual(new float2(6f, 6f), box.Extents);
            Assert.AreEqual(new float2(3f, 3f), box.HalfExtents);
            Assert.AreEqual(new float2(1f, 3f), box.Center);
        }

        /// <summary> A point exactly on the boundary is inside - a touching bullet is a hit. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Contains_IsInclusiveOnTheBoundary()
        {
            var box = Unit;

            Assert.IsTrue(box.Contains(float2.zero));
            Assert.IsTrue(box.Contains(new float2(1f, 1f)));
            Assert.IsTrue(box.Contains(new float2(-1f, 0f)));
            Assert.IsFalse(box.Contains(new float2(1.001f, 0f)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Overlaps_IsInclusiveOnTouchingEdges()
        {
            var box = Unit;

            Assert.IsTrue(box.Overlaps(new AABB2D(new float2(1f, 0f), new float2(2f, 1f))));
            Assert.IsFalse(box.Overlaps(new AABB2D(new float2(1.001f, 0f), new float2(2f, 1f))));
            // Separated on one axis alone is still separated.
            Assert.IsFalse(box.Overlaps(new AABB2D(new float2(-0.5f, 5f), new float2(0.5f, 6f))));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ContainsBox_IsTrueOnlyForAFullyEnclosedOne()
        {
            var box = Unit;

            Assert.IsTrue(box.Contains(new AABB2D(new float2(-0.5f, -0.5f), new float2(0.5f, 0.5f))));
            Assert.IsTrue(box.Contains(box));
            Assert.IsFalse(box.Contains(new AABB2D(new float2(-0.5f, -0.5f), new float2(1.5f, 0.5f))));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Encapsulate_GrowsToCoverThePointOrBoxAndNeverShrinks()
        {
            var box = Unit;
            box.Encapsulate(new float2(5f, 0f));

            Assert.AreEqual(5f, box.Max.x, Tolerance);
            Assert.AreEqual(1f, box.Max.y, Tolerance);

            var before = box;
            box.Encapsulate(new AABB2D(new float2(-0.5f, -0.5f), new float2(0.5f, 0.5f)));
            Assert.AreEqual(before.Min, box.Min);
            Assert.AreEqual(before.Max, box.Max);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Expand_TakesASignedDistance()
        {
            var box = Unit;
            box.Expand(1f);
            Assert.AreEqual(new float2(-2f, -2f), box.Min);
            Assert.AreEqual(new float2(2f, 2f), box.Max);

            box.Expand(-1f);
            Assert.AreEqual(new float2(-1f, -1f), box.Min);
            Assert.AreEqual(new float2(1f, 1f), box.Max);
        }

        // An inverted box is the sentinel every "grow from nothing" loop starts on (see
        // CollisionUtils.GetAABB, which seeds +inf/-inf), so IsValid has to answer for it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void IsValid_RejectsAnInvertedBox()
        {
            Assert.IsTrue(Unit.IsValid);
            Assert.IsTrue(new AABB2D(float2.zero, float2.zero).IsValid);
            Assert.IsFalse(new AABB2D(new float2(1f, 0f), new float2(-1f, 0f)).IsValid);
        }
    }
}
