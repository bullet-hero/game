using System;
using System.Collections.Generic;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.SDK.Utils;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Models
{
    // The shape editor's working model, deliberately outside the canvas that draws it. UI Toolkit
    // dispatches ChangeEvent only for a control attached to a live panel, so anything living inside
    // a VisualElement is untestable in EditMode by construction - the same reason GeneratorFormBuilder
    // routes every write through GeneratorForm.Write. Everything here is plain math over plain lists.
    //
    // The author edits POINTS and EDGES; triangles are derived, never edited. That is what makes a
    // corner shared by three triangles one thing to drag instead of three that quietly come apart -
    // the failure mode of the triangle-at-a-time editor this replaced. A triangle appears exactly
    // when three edges close a loop, so "draw the outline and it fills" needs no separate action.
    //
    // Edges themselves are editor-only state: the format stores triangles. An edge that never joins
    // a loop is therefore dropped on Save, with the count reported rather than silently swallowed.

    /// <summary> Points, the edges between them, and the triangles those edges close. </summary>
    public class ShapeMeshGraph
    {
        /// <summary> An undirected edge, normalized so (a,b) and (b,a) are the same value and a
        /// HashSet can do the deduplication. </summary>
        public readonly struct Edge : IEquatable<Edge>
        {
            public readonly int A;
            public readonly int B;

            public Edge(int a, int b)
            {
                A = math.min(a, b);
                B = math.max(a, b);
            }

            public bool Contains(int point) => A == point || B == point;
            public bool Equals(Edge other) => A == other.A && B == other.B;
            public override bool Equals(object obj) => obj is Edge other && Equals(other);
            public override int GetHashCode() => HashCode.Combine(A, B);
        }

        /// <summary> A whole graph, cheap to copy at these sizes - the editor's local undo step. </summary>
        public readonly struct Snapshot
        {
            public readonly float2[] Points;
            public readonly Edge[] Edges;

            public Snapshot(float2[] points, Edge[] edges)
            {
                Points = points;
                Edges = edges;
            }
        }

        private readonly List<float2> _points = new();
        private readonly HashSet<Edge> _edges = new();
        private readonly List<int3> _triangles = new();

        public IReadOnlyList<float2> Points => _points;
        public IReadOnlyCollection<Edge> Edges => _edges;
        public IReadOnlyList<int3> Triangles => _triangles;

        public int PointCount => _points.Count;
        public int EdgeCount => _edges.Count;
        public int TriangleCount => _triangles.Count;

        #region Editing

        /// <summary> Adds a point, clamped into the authored box. Returns its index, or -1 when the
        /// point cap is already reached. </summary>
        public int AddPoint(float2 point)
        {
            if (_points.Count >= ValueRules.MaxShapeVertices) return -1;

            _points.Add(Clamp(point));
            return _points.Count - 1;
        }

        public void MovePoint(int index, float2 point)
        {
            if (index < 0 || index >= _points.Count) return;
            _points[index] = Clamp(point);
        }

        /// <summary> Removes a point together with every edge touching it, and renumbers what
        /// remains. Nothing else in the editor holds a point index across this call. </summary>
        public void RemovePoint(int index)
        {
            if (index < 0 || index >= _points.Count) return;

            _points.RemoveAt(index);

            var survivors = new List<Edge>(_edges.Count);
            foreach (var edge in _edges)
            {
                if (edge.Contains(index)) continue;
                survivors.Add(new Edge(Shift(edge.A, index), Shift(edge.B, index)));
            }

            _edges.Clear();
            foreach (var edge in survivors) _edges.Add(edge);
            RebuildTriangles();
        }

        /// <summary> Connects two points. False when the edge is degenerate or already there. </summary>
        public bool AddEdge(int a, int b)
        {
            if (a == b) return false;
            if (a < 0 || b < 0 || a >= _points.Count || b >= _points.Count) return false;
            if (!_edges.Add(new Edge(a, b))) return false;

            RebuildTriangles();
            return true;
        }

        public bool RemoveEdge(int a, int b)
        {
            if (!_edges.Remove(new Edge(a, b))) return false;

            RebuildTriangles();
            return true;
        }

        public bool HasEdge(int a, int b) => a != b && _edges.Contains(new Edge(a, b));

        public void Clear()
        {
            _points.Clear();
            _edges.Clear();
            _triangles.Clear();
        }

        #endregion

        #region Queries

        /// <summary> Index of the point within <paramref name="maxDistance"/> of a position, nearest
        /// first, or -1. </summary>
        public int FindPoint(float2 position, float maxDistance)
        {
            var best = -1;
            var bestDistance = maxDistance;

            for (var i = 0; i < _points.Count; i++)
            {
                var distance = math.distance(_points[i], position);
                if (distance > bestDistance) continue;
                bestDistance = distance;
                best = i;
            }
            return best;
        }

        /// <summary> The edge whose segment passes within <paramref name="maxDistance"/> of a
        /// position, nearest first. False when there is none. </summary>
        public bool FindEdge(float2 position, float maxDistance, out Edge found)
        {
            found = default;
            var bestDistance = maxDistance;
            var hit = false;

            foreach (var edge in _edges)
            {
                var distance = DistanceToSegment(position, _points[edge.A], _points[edge.B]);
                if (distance > bestDistance) continue;
                bestDistance = distance;
                found = edge;
                hit = true;
            }
            return hit;
        }

        /// <summary> Points connected to nothing. They are legal while editing and dropped on Save. </summary>
        public void FindLoosePoints(List<int> loose)
        {
            loose.Clear();
            for (var i = 0; i < _points.Count; i++)
            {
                var connected = false;
                foreach (var edge in _edges)
                {
                    if (!edge.Contains(i)) continue;
                    connected = true;
                    break;
                }
                if (!connected) loose.Add(i);
            }
        }

        /// <summary> Edges that close no triangle. Same status as a loose point: fine to draw with,
        /// dropped on Save. </summary>
        public void FindLooseEdges(List<Edge> loose)
        {
            loose.Clear();
            foreach (var edge in _edges)
            {
                var used = false;
                foreach (var triangle in _triangles)
                {
                    if (!TriangleHasEdge(triangle, edge)) continue;
                    used = true;
                    break;
                }
                if (!used) loose.Add(edge);
            }
        }

        #endregion

        #region Triangles

        // Every 3-cycle in the edge graph is a triangle, found once each by only ever looking
        // "upwards": for the edge (a,b) with a<b, a third point c>b closes it when both (a,c) and
        // (b,c) exist. A quad with a diagonal therefore yields both of its triangles, which is what
        // an author drawing that diagonal is asking for.
        //
        // O(E*V) with a hash lookup per candidate, over a graph capped at 192 points. Rebuilt whole
        // on every edge edit rather than patched, because a single edge can create or destroy several
        // triangles at once and an incremental version would have to enumerate them anyway.

        private void RebuildTriangles()
        {
            _triangles.Clear();

            foreach (var edge in _edges)
            {
                for (var c = edge.B + 1; c < _points.Count; c++)
                {
                    if (!_edges.Contains(new Edge(edge.A, c))) continue;
                    if (!_edges.Contains(new Edge(edge.B, c))) continue;
                    _triangles.Add(new int3(edge.A, edge.B, c));
                }
            }
        }

        private static bool TriangleHasEdge(int3 triangle, Edge edge)
            => Matches(triangle.x, triangle.y, edge)
               || Matches(triangle.y, triangle.z, edge)
               || Matches(triangle.x, triangle.z, edge);

        private static bool Matches(int a, int b, Edge edge) => new Edge(a, b).Equals(edge);

        #endregion

        #region Load / Save

        /// <summary> Replaces the graph with an existing shape's geometry: every triangle's three
        /// sides become edges, so re-opening a shape lands the author back in the same editable
        /// state they saved from. </summary>
        public void Load(IReadOnlyList<Vector2Value> vertices, IReadOnlyList<int> indices)
        {
            Clear();
            if (vertices == null || indices == null) return;

            foreach (var vertex in vertices)
                _points.Add(vertex == null ? float2.zero : Clamp(new float2(vertex.X, vertex.Y)));

            for (var i = 0; i + 2 < indices.Count; i += 3)
            {
                var a = indices[i];
                var b = indices[i + 1];
                var c = indices[i + 2];
                if (!IsValid(a) || !IsValid(b) || !IsValid(c)) continue;

                _edges.Add(new Edge(a, b));
                _edges.Add(new Edge(b, c));
                _edges.Add(new Edge(a, c));
            }

            RebuildTriangles();
        }

        /// <summary>
        /// Produces the geometry to store, and reports everything it had to repair on the way.
        /// The repair itself is ShapeGeometryUtils.Sanitize - the same call validation makes - so a
        /// shape this editor accepts is by construction a shape the format accepts.
        /// </summary>
        public ShapeGeometryReport Build(out List<Vector2Value> vertices, out List<int> indices)
        {
            vertices = new List<Vector2Value>(_points.Count);
            foreach (var point in _points)
                vertices.Add(new Vector2Value(point.x, point.y));

            indices = new List<int>(_triangles.Count * 3);
            foreach (var triangle in _triangles)
            {
                indices.Add(triangle.x);
                indices.Add(triangle.y);
                indices.Add(triangle.z);
            }

            return ShapeGeometryUtils.Sanitize(vertices, indices);
        }

        #endregion

        #region Undo

        public Snapshot Capture()
        {
            var points = new float2[_points.Count];
            _points.CopyTo(points);

            var edges = new Edge[_edges.Count];
            _edges.CopyTo(edges);

            return new Snapshot(points, edges);
        }

        public void Restore(Snapshot snapshot)
        {
            Clear();
            if (snapshot.Points != null) _points.AddRange(snapshot.Points);
            if (snapshot.Edges != null)
            {
                foreach (var edge in snapshot.Edges) _edges.Add(edge);
            }
            RebuildTriangles();
        }

        #endregion

        private bool IsValid(int index) => index >= 0 && index < _points.Count;

        private static int Shift(int index, int removed) => index > removed ? index - 1 : index;

        private static float2 Clamp(float2 point) => new(
            math.clamp(point.x, ValueRules.MinShapePoint, ValueRules.MaxShapePoint),
            math.clamp(point.y, ValueRules.MinShapePoint, ValueRules.MaxShapePoint));

        private static float DistanceToSegment(float2 point, float2 a, float2 b)
        {
            var ab = b - a;
            var lengthSq = math.lengthsq(ab);
            if (lengthSq < 1e-12f) return math.distance(point, a);

            var t = math.saturate(math.dot(point - a, ab) / lengthSq);
            return math.distance(point, a + ab * t);
        }
    }
}
