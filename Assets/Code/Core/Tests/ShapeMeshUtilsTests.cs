using System.Collections.Generic;
using BH.Core.Models.States;
using BH.Core.Utils;
using NUnit.Framework;
using Unity.Mathematics;

namespace BH.Core.Tests
{
    // Two invariants carry the whole bake. Welding is what makes the indexed form worth storing,
    // and winding is what decides whether a triangle is drawn at all - the shape materials cull
    // back faces, so a flipped triangle vanishes instead of erroring, which is the kind of bug that
    // is only ever found by looking at the screen.

    public class ShapeMeshUtilsTests
    {
        private static readonly float2 A = new(0f, 0f);
        private static readonly float2 B = new(1f, 0f);
        private static readonly float2 C = new(1f, 1f);
        private static readonly float2 D = new(0f, 1f);

        // A unit quad as two triangles sharing the A-C diagonal: 6 corners, 4 distinct points.
        private static List<TriangleColliderState> MakeQuadSoup() => new()
        {
            new TriangleColliderState(A, B, C),
            new TriangleColliderState(A, C, D),
        };

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void BuildIndexed_SharedEdge_WeldsToFourVertices()
        {
            var vertices = new List<float2>();
            var indices = new List<int>();

            ShapeMeshUtils.BuildIndexed(MakeQuadSoup(), vertices, indices);

            Assert.AreEqual(4, vertices.Count);
            Assert.AreEqual(6, indices.Count);
        }

        // The source is PhysicsComposer output, whose adjacent polygons do not agree bit for bit on
        // a shared edge. Welding on a grid is what turns that near-agreement into one vertex.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void BuildIndexed_PointsWithinGridPrecision_WeldTogether()
        {
            var soup = new List<TriangleColliderState>
            {
                new(A, B, C),
                new(new float2(1e-7f, 1e-7f), C, D),
            };

            var vertices = new List<float2>();
            var indices = new List<int>();
            ShapeMeshUtils.BuildIndexed(soup, vertices, indices);

            Assert.AreEqual(4, vertices.Count, "a point a tenth of the weld grid away stayed separate");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void BuildIndexed_PointsFurtherApartThanTheGrid_StaySeparate()
        {
            var soup = new List<TriangleColliderState>
            {
                new(A, B, C),
                new(new float2(0.01f, 0.01f), C, D),
            };

            var vertices = new List<float2>();
            var indices = new List<int>();
            ShapeMeshUtils.BuildIndexed(soup, vertices, indices);

            Assert.AreEqual(5, vertices.Count);
        }

        // PhysicsComposer's NOT operation - what every _T outline is built from - leaves the inner
        // fan wound opposite to the outer one. Half of every ring would be culled away without this.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void BuildIndexed_ClockwiseInput_IsReWoundCounterClockwise()
        {
            var soup = new List<TriangleColliderState> { new(A, C, B) }; // clockwise
            Assert.Less(ShapeMeshUtils.SignedDoubleArea(A, C, B), 0f, "test fixture is not clockwise");

            var vertices = new List<float2>();
            var indices = new List<int>();
            ShapeMeshUtils.BuildIndexed(soup, vertices, indices);

            Assert.AreEqual(0, ShapeMeshUtils.CountBackFacing(vertices, indices));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void BuildIndexed_MixedWinding_LeavesNoBackFaces()
        {
            var soup = new List<TriangleColliderState>
            {
                new(A, B, C), // counter-clockwise
                new(A, D, C), // clockwise
            };

            var vertices = new List<float2>();
            var indices = new List<int>();
            ShapeMeshUtils.BuildIndexed(soup, vertices, indices);

            Assert.AreEqual(0, ShapeMeshUtils.CountBackFacing(vertices, indices));
        }

        // Collision reads triples and the asset stores indices, so this round trip is the contract
        // that keeps the vendored collision package untouched by the storage change.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ExpandTriangles_RoundTripsTheSoup_UpToWinding()
        {
            var vertices = new List<float2>();
            var indices = new List<int>();
            ShapeMeshUtils.BuildIndexed(MakeQuadSoup(), vertices, indices);

            var expanded = new List<TriangleColliderState>();
            ShapeMeshUtils.ExpandTriangles(vertices, indices, expanded);

            Assert.AreEqual(2, expanded.Count);
            // Containment is what collision tests, so the three points matter and their order does
            // not - which is exactly why re-winding on the way in is safe.
            CollectionAssert.AreEquivalent(new[] { A, B, C },
                new[] { expanded[0].point1, expanded[0].point2, expanded[0].point3 });
            CollectionAssert.AreEquivalent(new[] { A, C, D },
                new[] { expanded[1].point1, expanded[1].point2, expanded[1].point3 });
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void BuildIndexed_EmptySoup_ProducesNothing()
        {
            var vertices = new List<float2> { A };
            var indices = new List<int> { 0 };

            ShapeMeshUtils.BuildIndexed(new List<TriangleColliderState>(), vertices, indices);

            Assert.AreEqual(0, vertices.Count);
            Assert.AreEqual(0, indices.Count);
        }

        // ==================== normalization ====================

        // The 31 odd-vertex presets (Triangle, Pentagon, Heptagon, Nonagon and their families) are
        // authored off-centre, reaching 0.577 on one side. A mesh replaces the ATLAS CELL, so it has
        // to occupy [-0.5, 0.5] or every authored level shifts.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetNormalization_OffCentreTriangle_CentresItWithoutScaling()
        {
            // The shipped Triangle's vertical extent: 0.577 up, 0.289 down. Spans 0.866 - it fits,
            // it is just not centred.
            var vertices = new List<float2>
            {
                new(-0.5f, -0.289f),
                new(0.5f, -0.289f),
                new(0f, 0.577f),
            };

            ShapeMeshUtils.GetNormalization(vertices, out var offset, out var scale);

            Assert.AreEqual(1f, scale, 1e-6f, "a shape that already fits must not be shrunk");
            Assert.AreEqual(0f, offset.x, 1e-6f);
            Assert.AreEqual(-0.144f, offset.y, 1e-3f);

            foreach (var vertex in vertices)
            {
                var normalized = (vertex + offset) * scale;
                Assert.LessOrEqual(math.abs(normalized.y), 0.5f + 1e-5f);
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetNormalization_AlreadyCentredUnitQuad_IsIdentity()
        {
            var vertices = new List<float2>
            {
                new(-0.5f, -0.5f), new(0.5f, -0.5f), new(0.5f, 0.5f), new(-0.5f, 0.5f),
            };

            ShapeMeshUtils.GetNormalization(vertices, out var offset, out var scale);

            Assert.AreEqual(1f, scale, 1e-6f);
            Assert.AreEqual(0f, offset.x, 1e-6f);
            Assert.AreEqual(0f, offset.y, 1e-6f);
        }

        // The scale branch never fires on current data. It exists so a future shape that genuinely
        // is too big fails visibly small rather than invisibly clipped, and uniformly so it keeps
        // its aspect instead of being squashed along one axis.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetNormalization_OversizedShape_ShrinksUniformly()
        {
            var vertices = new List<float2>
            {
                new(-1f, -0.25f), new(1f, -0.25f), new(1f, 0.25f), new(-1f, 0.25f),
            };

            ShapeMeshUtils.GetNormalization(vertices, out var offset, out var scale);

            Assert.AreEqual(0.5f, scale, 1e-6f);
            foreach (var vertex in vertices)
            {
                var normalized = (vertex + offset) * scale;
                Assert.LessOrEqual(math.abs(normalized.x), 0.5f + 1e-5f);
                Assert.LessOrEqual(math.abs(normalized.y), 0.5f + 1e-5f);
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetNormalization_NoVertices_IsIdentity()
        {
            ShapeMeshUtils.GetNormalization(new List<float2>(), out var offset, out var scale);

            Assert.AreEqual(1f, scale);
            Assert.AreEqual(float2.zero, offset);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SignedDoubleArea_SignsMatchWinding()
        {
            Assert.Greater(ShapeMeshUtils.SignedDoubleArea(A, B, C), 0f);
            Assert.Less(ShapeMeshUtils.SignedDoubleArea(A, C, B), 0f);
        }
    }
}
