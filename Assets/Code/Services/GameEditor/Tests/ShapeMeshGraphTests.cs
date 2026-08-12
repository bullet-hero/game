using System.Collections.Generic;
using System.Linq;
using BH.SDK.Rules;
using BH.SDK.Utils;
using BH.Services.GameEditor.Models;
using NUnit.Framework;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Tests
{
    // The graph is where the editor's whole "points and lines, triangles appear" promise lives, and
    // every one of its failure modes is silent on screen: a triangle that quietly fails to appear, an
    // index that shifts under a deletion, a save that drops geometry the author still sees drawn.
    // It is deliberately UI-free so all of that is assertable here rather than by clicking.

    /// <summary> ShapeMeshGraph: point/edge editing, triangle derivation, and the Save round trip. </summary>
    public class ShapeMeshGraphTests
    {
        /// <summary> Four corners of the unit box, added in counter-clockwise order. </summary>
        private static ShapeMeshGraph Square()
        {
            var graph = new ShapeMeshGraph();
            graph.AddPoint(new float2(-0.5f, -0.5f));
            graph.AddPoint(new float2(0.5f, -0.5f));
            graph.AddPoint(new float2(0.5f, 0.5f));
            graph.AddPoint(new float2(-0.5f, 0.5f));
            return graph;
        }

        private static void Ring(ShapeMeshGraph graph, params int[] points)
        {
            for (var i = 0; i < points.Length; i++)
                graph.AddEdge(points[i], points[(i + 1) % points.Length]);
        }

        #region Triangles from edges

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ThreeEdges_CloseATriangle()
        {
            var graph = Square();

            graph.AddEdge(0, 1);
            Assert.AreEqual(0, graph.TriangleCount, "one edge closes nothing");
            graph.AddEdge(1, 2);
            Assert.AreEqual(0, graph.TriangleCount, "two edges close nothing");
            graph.AddEdge(0, 2);

            Assert.AreEqual(1, graph.TriangleCount);
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, Sorted(graph.Triangles[0]));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void RemovingAnEdge_RemovesItsTriangle()
        {
            var graph = Square();
            Ring(graph, 0, 1, 2);

            graph.RemoveEdge(0, 2);

            Assert.AreEqual(0, graph.TriangleCount);
            Assert.AreEqual(2, graph.EdgeCount, "the other two edges stay");
        }

        // The case the "draw an outline and it fills" promise has to get right: a quad's diagonal is
        // one edge that creates two triangles at once, which is exactly what an author drawing it
        // expects and what an incremental triangle updater would be most likely to miss.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void QuadWithDiagonal_YieldsBothTriangles()
        {
            var graph = Square();
            Ring(graph, 0, 1, 2, 3);
            Assert.AreEqual(0, graph.TriangleCount, "a four-edge loop is not a triangle");

            graph.AddEdge(0, 2);

            Assert.AreEqual(2, graph.TriangleCount);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EachTriangle_IsFoundExactlyOnce()
        {
            var graph = Square();
            Ring(graph, 0, 1, 2);

            // Three edges, any of which could be the one that "discovers" the loop.
            Assert.AreEqual(1, graph.TriangleCount);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void DegenerateEdges_AreRejected()
        {
            var graph = Square();

            Assert.IsFalse(graph.AddEdge(1, 1), "a point cannot connect to itself");
            Assert.IsFalse(graph.AddEdge(0, 99), "an out-of-range point is not connectable");
            Assert.IsTrue(graph.AddEdge(0, 1));
            Assert.IsFalse(graph.AddEdge(1, 0), "the same edge in the other direction is the same edge");
            Assert.AreEqual(1, graph.EdgeCount);
        }

        #endregion

        #region Deletion

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RemovingAPoint_DropsItsEdgesAndRenumbersTheRest()
        {
            var graph = Square();
            Ring(graph, 0, 1, 2, 3);
            graph.AddEdge(0, 2);
            Assert.AreEqual(2, graph.TriangleCount);

            // Point 0 is a corner of both triangles, so both must go with it.
            graph.RemovePoint(0);

            Assert.AreEqual(3, graph.PointCount);
            Assert.AreEqual(0, graph.TriangleCount);
            Assert.AreEqual(2, graph.EdgeCount, "only the edges not touching point 0 survive");

            // What was 1,2,3 is now 0,1,2 - and the surviving edges must have moved with them, not
            // stayed pointing at the old numbers.
            Assert.IsTrue(graph.HasEdge(0, 1));
            Assert.IsTrue(graph.HasEdge(1, 2));
            Assert.AreEqual(new float2(0.5f, -0.5f).x, graph.Points[0].x, 1e-5f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void RemovingAMiddlePoint_ShiftsOnlyHigherIndices()
        {
            var graph = Square();
            graph.AddEdge(0, 3);

            graph.RemovePoint(1);

            Assert.IsTrue(graph.HasEdge(0, 2), "index 3 became 2, index 0 stayed");
        }

        #endregion

        #region Loose geometry

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void LoosePointsAndEdges_AreReported()
        {
            var graph = Square();
            Ring(graph, 0, 1, 2);
            graph.AddEdge(2, 3); // dangles off the triangle, closes nothing

            var loosePoints = new List<int>();
            var looseEdges = new List<ShapeMeshGraph.Edge>();
            graph.FindLoosePoints(loosePoints);
            graph.FindLooseEdges(looseEdges);

            CollectionAssert.IsEmpty(loosePoints, "point 3 is connected, even if to nothing useful");
            Assert.AreEqual(1, looseEdges.Count);
            Assert.AreEqual(new ShapeMeshGraph.Edge(2, 3), looseEdges[0]);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void AnUnconnectedPoint_IsLoose()
        {
            var graph = Square();
            Ring(graph, 0, 1, 2);

            var loose = new List<int>();
            graph.FindLoosePoints(loose);

            CollectionAssert.AreEqual(new[] { 3 }, loose);
        }

        #endregion

        #region Queries

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FindPoint_PrefersTheNearest()
        {
            var graph = new ShapeMeshGraph();
            graph.AddPoint(new float2(0f, 0f));
            graph.AddPoint(new float2(0.05f, 0f));

            Assert.AreEqual(1, graph.FindPoint(new float2(0.04f, 0f), 0.1f));
            Assert.AreEqual(0, graph.FindPoint(new float2(0.01f, 0f), 0.1f));
            Assert.AreEqual(-1, graph.FindPoint(new float2(0.4f, 0.4f), 0.05f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FindEdge_HitsTheSegmentNotJustItsEnds()
        {
            var graph = Square();
            graph.AddEdge(0, 1); // the bottom edge, y = -0.5

            Assert.IsTrue(graph.FindEdge(new float2(0f, -0.49f), 0.05f, out var found));
            Assert.AreEqual(new ShapeMeshGraph.Edge(0, 1), found);
            Assert.IsFalse(graph.FindEdge(new float2(0f, 0.4f), 0.05f, out _));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void PointsAreClampedIntoTheAuthoredBox()
        {
            var graph = new ShapeMeshGraph();
            graph.AddPoint(new float2(5f, -5f));

            Assert.AreEqual(ValueRules.MaxShapePoint, graph.Points[0].x, 1e-5f);
            Assert.AreEqual(ValueRules.MinShapePoint, graph.Points[0].y, 1e-5f);
        }

        #endregion

        #region Save / Load

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Build_DropsLooseGeometryAndReportsIt()
        {
            var graph = Square();
            Ring(graph, 0, 1, 2);
            graph.AddPoint(new float2(0.2f, 0.2f)); // never connected

            var report = graph.Build(out var vertices, out var indices);

            Assert.AreEqual(3, vertices.Count, "point 3 and the spare both go");
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, indices);
            Assert.AreEqual(2, report.OrphanVertices);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Build_FixesWindingSoNothingIsCulled()
        {
            var graph = new ShapeMeshGraph();
            // Clockwise on screen - back-facing, and invisible without the repair.
            graph.AddPoint(new float2(-0.5f, -0.5f));
            graph.AddPoint(new float2(-0.5f, 0.5f));
            graph.AddPoint(new float2(0.5f, -0.5f));
            Ring(graph, 0, 1, 2);

            graph.Build(out var vertices, out var indices);

            Assert.AreEqual(0, ShapeGeometryUtils.CountBackFacing(vertices, indices));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Build_LeavesTheGraphAlone()
        {
            // The issues panel calls Build on every edit purely to describe what Save would do; if
            // that mutated the graph, merely looking at a shape would edit it.
            var graph = Square();
            Ring(graph, 0, 1, 2);

            graph.Build(out _, out _);

            Assert.AreEqual(4, graph.PointCount);
            Assert.AreEqual(1, graph.TriangleCount);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void LoadAfterBuild_RestoresTheSameEditableGraph()
        {
            var graph = Square();
            Ring(graph, 0, 1, 2, 3);
            graph.AddEdge(0, 2);
            graph.Build(out var vertices, out var indices);

            var reopened = new ShapeMeshGraph();
            reopened.Load(vertices, indices);

            Assert.AreEqual(4, reopened.PointCount);
            Assert.AreEqual(2, reopened.TriangleCount);
            // The outer ring plus the diagonal - every side of every triangle came back as an edge.
            Assert.AreEqual(5, reopened.EdgeCount);
        }

        #endregion

        #region Undo

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Snapshot_RestoresPointsEdgesAndDerivedTriangles()
        {
            var graph = Square();
            Ring(graph, 0, 1, 2);
            var snapshot = graph.Capture();

            graph.RemovePoint(0);
            Assert.AreEqual(0, graph.TriangleCount);

            graph.Restore(snapshot);

            Assert.AreEqual(4, graph.PointCount);
            Assert.AreEqual(3, graph.EdgeCount);
            Assert.AreEqual(1, graph.TriangleCount, "triangles are derived again, not stored");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Snapshot_IsDetachedFromLaterEdits()
        {
            var graph = Square();
            var snapshot = graph.Capture();

            graph.MovePoint(0, new float2(0.25f, 0.25f));
            graph.Restore(snapshot);

            Assert.AreEqual(-0.5f, graph.Points[0].x, 1e-5f);
        }

        #endregion

        private static int[] Sorted(int3 triangle)
            => new[] { triangle.x, triangle.y, triangle.z }.OrderBy(i => i).ToArray();
    }
}
