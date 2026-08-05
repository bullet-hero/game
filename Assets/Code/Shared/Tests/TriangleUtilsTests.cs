using BH.Shared.Utils;
using NUnit.Framework;
using Unity.Mathematics;

namespace BH.Shared.Tests
{
    public class TriangleUtilsTests
    {
        private const float Epsilon = 1e-4f;

        // Right triangle: a=(0,0), b=(4,0), c=(0,4)
        private static readonly float2 A = new(0f, 0f);
        private static readonly float2 B = new(4f, 0f);
        private static readonly float2 C = new(0f, 4f);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetClosestPointOnTriangle_PointInsideTriangle_ReturnsPointItself()
        {
            var p = new float2(1f, 1f);
            var result = TriangleUtils.GetClosestPointOnTriangle(p, A, B, C);
            Assert.Less(math.distance(p, result), Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetClosestPointOnTriangle_PointOnVertex_ReturnsSameVertex()
        {
            var result = TriangleUtils.GetClosestPointOnTriangle(A, A, B, C);
            Assert.Less(math.distance(A, result), Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetClosestPointOnTriangle_PointBeyondVertex_SnapsToNearestVertex()
        {
            var farBeyondA = new float2(-10f, -10f);
            var result = TriangleUtils.GetClosestPointOnTriangle(farBeyondA, A, B, C);
            Assert.Less(math.distance(A, result), Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetClosestPointOnTriangle_PointOutsideEdgeAb_ProjectsOntoEdge()
        {
            // Directly below the midpoint of AB (the x-axis edge from (0,0) to (4,0)).
            var p = new float2(2f, -5f);
            var result = TriangleUtils.GetClosestPointOnTriangle(p, A, B, C);
            Assert.Less(math.distance(new float2(2f, 0f), result), Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetClosestPointOnTriangle_PointOutsideHypotenuse_ProjectsOntoEdge()
        {
            // Far along the outward normal of the hypotenuse BC, closest point should land on it.
            var midBc = (B + C) * 0.5f;
            var outward = new float2(1f, 1f); // normal direction away from the right-angle corner
            var p = midBc + outward * 5f;

            var result = TriangleUtils.GetClosestPointOnTriangle(p, A, B, C);

            Assert.Less(math.distance(midBc, result), Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetClosestPointOnTriangle_DegenerateTriangle_DoesNotThrow()
        {
            // a, b, c collinear - the triangle has zero area.
            var degenerateA = new float2(0f, 0f);
            var degenerateB = new float2(1f, 0f);
            var degenerateC = new float2(2f, 0f);

            Assert.DoesNotThrow(() =>
                TriangleUtils.GetClosestPointOnTriangle(new float2(1f, 5f), degenerateA, degenerateB, degenerateC));
        }
    }
}
