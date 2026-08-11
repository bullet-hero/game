using System.Collections.Generic;
using BH.Core.Models.States;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Core.Utils
{
    /// <summary>
    /// Converts a shape's authored geometry between the two layouts its two consumers want:
    /// indexed vertices for rendering, flat triangle triples for collision.
    /// </summary>
    public static class ShapeMeshUtils
    {
        // Rendering and collision genuinely disagree about layout, so the asset stores one form and
        // this file produces the other. Indexed is the authored one: a mesh wants shared vertices
        // (the GPU's post-transform cache only ever hits on an index buffer, and a welded ring is
        // roughly a third of the vertices an unwelded one has, which matters at a measured 191 ALU
        // per vertex). Collision wants the opposite - CollisionCircleShapeJob reads three points and
        // nothing else, so contiguous triples beat three indirections into a vertex array.
        //
        // Welding is authored rather than inferred for a reason. The source of this data is
        // Unity.U2D.Physics.PhysicsComposer, whose adjacent polygons do NOT agree bit for bit on a
        // shared edge, so welding at bake time can only ever be an epsilon guess. Doing it once, in
        // the asset, turns it into a fact.

        /// <summary> Grid the weld snaps to. Shapes live in roughly [-0.58, 0.58], so 1e-5 is far
        /// finer than any authored detail and far coarser than the noise it is meant to absorb. </summary>
        private const float WeldPrecision = 100000f;

        // A baked mesh is NORMALIZED into [-0.5, 0.5] - centred on its own bounding box, and scaled
        // down if it is somehow larger than the box. Storage and expansion are untouched by this, so
        // collision and the editor's preview keep seeing byte-identical authored coordinates.
        //
        // The normalization exists because a mesh replaces the ATLAS CELL: the art is drawn inside
        // the cell, i.e. inside [-0.5, 0.5], and the geometry has to occupy the same box or every
        // authored level shifts. It is deliberately derived from the geometry itself rather than from
        // VisualPivot - that field is UI-only, nothing at runtime reads it, and hanging render
        // correctness off a field maintained for previews would break silently the first time one of
        // them disagreed. For the shipped shapes the two happen to produce the same offset, which is
        // a coincidence worth not depending on.
        //
        // 31 of the 80 presets need this: every odd-vertex polygon (Triangle, Pentagon, Heptagon,
        // Nonagon and their families) is authored off-centre, reaching 0.577 on one side while
        // staying well inside the box on the other. Their EXTENT already fits - Triangle spans 0.866
        // - so centring alone is what brings them in, and the scale branch below never fires on
        // current data. It is there so a future shape that genuinely is too big fails visibly small
        // rather than invisibly clipped.

        /// <summary> Welds a triangle soup into indexed geometry, in authored coordinates. </summary>
        public static void BuildIndexed(IReadOnlyList<TriangleColliderState> triangles,
            List<float2> vertices, List<int> indices)
        {
            vertices.Clear();
            indices.Clear();
            if (triangles == null || triangles.Count == 0) return;

            var lookup = new Dictionary<int2, int>(triangles.Count * 3);

            for (var i = 0; i < triangles.Count; i++)
            {
                var triangle = triangles[i];
                var a = Weld(triangle.point1, vertices, lookup);
                var b = Weld(triangle.point2, vertices, lookup);
                var c = Weld(triangle.point3, vertices, lookup);

                // Winding is normalized on the way in, because the source does not agree with itself.
                // PhysicsComposer's NOT operation - what every _T outline is built from - leaves the
                // inner fan wound opposite to the outer one, so a ring arrives half clockwise and half
                // counter-clockwise. That is invisible to collision, which never asks which side a
                // triangle faces, and fatal to rendering: the materials cull back faces, so half of
                // every ring would simply not be drawn. 117 of the 1020 shipped triangles were in that
                // state before this existed.
                if (SignedDoubleArea(triangle.point1, triangle.point2, triangle.point3) < 0f)
                    (b, c) = (c, b);

                indices.Add(a);
                indices.Add(b);
                indices.Add(c);
            }
        }

        /// <summary> How many triangles face away from the camera - see BuildIndexed. Zero is the
        /// invariant every baked shape has to satisfy. </summary>
        public static int CountBackFacing(IReadOnlyList<float2> vertices, IReadOnlyList<int> indices)
        {
            if (vertices == null || indices == null) return 0;

            var count = 0;
            for (var i = 0; i + 2 < indices.Count; i += 3)
            {
                if (SignedDoubleArea(vertices[indices[i]], vertices[indices[i + 1]], vertices[indices[i + 2]]) < 0f)
                    count++;
            }
            return count;
        }

        private static int Weld(float2 point, List<float2> vertices, Dictionary<int2, int> lookup)
        {
            var key = new int2((int)math.round(point.x * WeldPrecision), (int)math.round(point.y * WeldPrecision));
            if (lookup.TryGetValue(key, out var existing)) return existing;

            var index = vertices.Count;
            vertices.Add(point);
            lookup.Add(key, index);
            return index;
        }

        /// <summary>
        /// Expands indexed geometry back into the flat triples the collision jobs read. This is what
        /// keeps the vendored collision package untouched by the storage change.
        /// </summary>
        public static void ExpandTriangles(IReadOnlyList<float2> vertices, IReadOnlyList<int> indices,
            List<TriangleColliderState> triangles)
        {
            triangles.Clear();
            if (vertices == null || indices == null) return;

            for (var i = 0; i + 2 < indices.Count; i += 3)
            {
                triangles.Add(new TriangleColliderState(
                    vertices[indices[i]],
                    vertices[indices[i + 1]],
                    vertices[indices[i + 2]]));
            }
        }

        /// <summary>
        /// Builds the render mesh. Position only - no UV channel, because the fragment shader derives
        /// its gradient/atlas coordinate from <c>positionOS.xy + 0.5</c>, which is exactly the
        /// bounding-box coordinate the quad's UV used to supply, so authored levels look identical.
        /// </summary>
        public static Mesh CreateMesh(IReadOnlyList<float2> vertices, IReadOnlyList<int> indices, string name)
        {
            var mesh = new Mesh { name = name };

            GetNormalization(vertices, out var offset, out var scale);

            var positions = new Vector3[vertices.Count];
            for (var i = 0; i < vertices.Count; i++)
            {
                var vertex = (vertices[i] + offset) * scale;
                positions[i] = new Vector3(vertex.x, vertex.y, 0f);
            }

            var triangleIndices = new int[indices.Count];
            for (var i = 0; i < indices.Count; i++)
                triangleIndices[i] = indices[i];

            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.vertices = positions;
            mesh.triangles = triangleIndices;
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(1f, 1f, 0f));

            return mesh;
        }

        /// <summary>
        /// Offset and uniform scale that put a shape's authored geometry inside [-0.5, 0.5], centred
        /// on its own bounding box. Scale is 1 unless the shape is genuinely wider or taller than the
        /// box, which none of the shipped ones are.
        /// </summary>
        public static void GetNormalization(IReadOnlyList<float2> vertices, out float2 offset, out float scale)
        {
            offset = float2.zero;
            scale = 1f;
            if (vertices == null || vertices.Count == 0) return;

            var min = new float2(float.MaxValue);
            var max = new float2(float.MinValue);
            for (var i = 0; i < vertices.Count; i++)
            {
                min = math.min(min, vertices[i]);
                max = math.max(max, vertices[i]);
            }

            offset = -(min + max) * 0.5f;

            var size = max - min;
            var largest = math.max(size.x, size.y);
            // Uniform, so a shape that has to shrink keeps its aspect instead of being squashed into
            // the box along one axis only.
            if (largest > 1f) scale = 1f / largest;
        }

        /// <summary> Signed double area of a triangle. Positive and negative windings render into
        /// opposite faces, and the shape materials cull one of them, so a bake that silently flips a
        /// triangle makes it vanish rather than error. </summary>
        public static float SignedDoubleArea(float2 a, float2 b, float2 c)
            => (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y);
    }
}
