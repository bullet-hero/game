using System.Collections.Generic;
using BH.Core.Models.States;
using BH.SDK.Models.Values;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Core.Utils
{
    /// <summary>
    /// Converts a shape's authored geometry between the two layouts its two consumers want:
    /// indexed vertices for rendering, flat triangle triples for collision.
    /// </summary>
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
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

        // NOTHING here moves a shape's coordinates. Both consumers - the render mesh and the
        // collision soup - get exactly what was authored, so they agree by construction rather than
        // by two call sites remembering to pass the same flag.
        //
        // A shape is allowed to reach outside [-0.5, 0.5]; 31 of the 80 presets do, and that is not a
        // mistake to correct here. Where a shape sits inside its object is decided by the object's
        // own pivot against the quad bounds, not by re-centring the geometry - re-centring moved
        // every one of those presets off the reference points they were authored against.

        /// <summary> Welds a triangle soup into indexed geometry, in authored coordinates. </summary>
        public static void BuildIndexed(IReadOnlyList<TriangleShapeState> triangles,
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
                // counter-clockwise. Collision never asks which side a triangle faces, so what this
                // buys is one convention to convert FROM: 117 of the 1020 shipped triangles were
                // wound the other way, and a renderer that culls anything would have dropped exactly
                // those. Counter-clockwise here is the authored convention, and it is the OPPOSITE of
                // what Unity calls front-facing - CreateMesh flips each triangle on the way out.
                if (SignedDoubleArea(triangle.point1, triangle.point2, triangle.point3) < 0f)
                    (b, c) = (c, b);

                indices.Add(a);
                indices.Add(b);
                indices.Add(c);
            }
        }

        /// <summary> How many triangles disagree with the authored counter-clockwise convention -
        /// see BuildIndexed. Zero is the invariant every baked shape has to satisfy; it says nothing
        /// about which way the RENDER mesh faces, since CreateMesh flips it. </summary>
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
        /// Expands indexed geometry back into the flat triples the collision jobs read, in authored
        /// coordinates. This is what keeps the vendored collision package untouched by the storage
        /// change.
        /// </summary>
        public static void ExpandTriangles(IReadOnlyList<float2> vertices, IReadOnlyList<int> indices,
            List<TriangleShapeState> triangles)
        {
            triangles.Clear();
            if (vertices == null || indices == null) return;

            for (var i = 0; i + 2 < indices.Count; i += 3)
            {
                triangles.Add(new TriangleShapeState(
                    vertices[indices[i]],
                    vertices[indices[i + 1]],
                    vertices[indices[i + 2]]));
            }
        }

        /// <summary> The SDK-model overload: a user-authored shape's corners are Vector2Value. </summary>
        public static void ExpandTriangles(IReadOnlyList<Vector2Value> vertices, IReadOnlyList<int> indices,
            List<TriangleShapeState> triangles)
        {
            triangles.Clear();
            if (vertices == null || indices == null) return;

            for (var i = 0; i + 2 < indices.Count; i += 3)
            {
                triangles.Add(new TriangleShapeState(
                    ToFloat2(vertices[indices[i]]),
                    ToFloat2(vertices[indices[i + 1]]),
                    ToFloat2(vertices[indices[i + 2]])));
            }
        }

        private static float2 ToFloat2(Vector2Value value) => new(value.X, value.Y);

        // Every channel past POSITION is here for a consumer OTHER than the game's own shape shader.
        // Unlit2D_*.shader computes positionOS.xy + 0.5 in the vertex stage and reads neither
        // TEXCOORD0, NORMAL nor TANGENT, so ECS rendering is byte-for-byte what it always was; a VFX
        // graph's mesh output has no such freedom - the vertex stream is its only source, and a mesh
        // missing a channel it expects either samples one texel (UV) or does not draw at all.
        //
        // The triangle order is FLIPPED against the authored data, and that is the whole reason a
        // shape mesh renders anywhere except this game. Authored geometry is counter-clockwise
        // (BuildIndexed), Unity's front face is clockwise, and the two shape materials happen to set
        // _Cull Off - so every one of these meshes has been drawn back-face-first all along and
        // nothing here could notice. A plain MeshRenderer notices, and so does a VFX mesh output:
        // both cull back faces by default and drew nothing at all.
        //
        // Flipping here rather than in BuildIndexed keeps the authored indices untouched - collision
        // reads the same list, and it is what a level file and every shape preset already store.
        //
        // The normal then points -Z, the side the flipped winding presents and the side a 2D camera
        // looks from - the same value Unity's own Quad carries, now for the same reason.
        //
        // The cost is 24 bytes per vertex on a mesh of a few dozen, and these are drawn instanced -
        // measured against a particle system that draws nothing at all, it is not a trade.

        /// <summary>
        /// Builds the render mesh: positions, the bounding-box UV (<c>positionOS.xy + 0.5</c>, the
        /// coordinate the old quad's UV carried, deliberately unnormalized so the 31 presets
        /// reaching past [-0.5, 0.5] keep landing where they always did), the flat normal and tangent
        /// every general-purpose renderer expects, and clockwise triangles.
        /// </summary>
        public static Mesh CreateMesh(IReadOnlyList<float2> vertices, IReadOnlyList<int> indices, string name)
        {
            var mesh = new Mesh { name = name };

            var positions = new Vector3[vertices.Count];
            for (var i = 0; i < vertices.Count; i++)
                positions[i] = new Vector3(vertices[i].x, vertices[i].y, 0f);

            var triangleIndices = BuildFrontFacingIndices(positions, indices);

            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.vertices = positions;
            mesh.uv = BuildBoundingBoxUV(positions);
            mesh.normals = BuildFlatNormals(positions.Length);
            mesh.tangents = BuildFlatTangents(positions.Length);
            mesh.triangles = triangleIndices;

            // Measured, not assumed to be the unit box. That assumption held only while every mesh
            // was normalized into [-0.5, 0.5]; a preset reaching 0.577 would now claim bounds smaller
            // than itself, and ShapeMeshBaker folds these into the union bounds every render
            // prototype gets - too-small bounds make objects vanish near the frustum edge, which
            // reads as a culling bug and is miserable to trace back to here.
            mesh.RecalculateBounds();

            return mesh;
        }

        /// <summary>
        /// The SDK-model overload: builds a user-authored shape's mesh from its stored corners. Same
        /// rule as the built-in path above - what was authored is what is drawn.
        /// </summary>
        public static Mesh CreateMesh(IReadOnlyList<Vector2Value> vertices, IReadOnlyList<int> indices,
            string name)
        {
            var positions = new Vector3[vertices.Count];
            for (var i = 0; i < vertices.Count; i++)
                positions[i] = new Vector3(vertices[i].X, vertices[i].Y, 0f);

            var triangleIndices = BuildFrontFacingIndices(positions, indices);

            var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.vertices = positions;
            mesh.uv = BuildBoundingBoxUV(positions);
            mesh.normals = BuildFlatNormals(positions.Length);
            mesh.tangents = BuildFlatTangents(positions.Length);
            mesh.triangles = triangleIndices;
            mesh.RecalculateBounds();
            return mesh;
        }

        // Each triangle is emitted in whichever order gives a NEGATIVE signed area (clockwise in XY),
        // rather than reversed blindly: authored data is normalized counter-clockwise by
        // BuildIndexed, but a level's own shape reaches here through the SDK's Sanitize instead, and
        // a mesh must not depend on two separate normalizers agreeing forever.

        /// <summary> The authored indices, re-ordered so every triangle faces the camera under
        /// Unity's clockwise front-face rule. </summary>
        private static int[] BuildFrontFacingIndices(IReadOnlyList<Vector3> positions,
            IReadOnlyList<int> indices)
        {
            var result = new int[indices.Count];
            for (var i = 0; i + 2 < indices.Count; i += 3)
            {
                int a = indices[i], b = indices[i + 1], c = indices[i + 2];

                if (a >= 0 && b >= 0 && c >= 0 &&
                    a < positions.Count && b < positions.Count && c < positions.Count &&
                    SignedDoubleArea(ToFloat2(positions[a]), ToFloat2(positions[b]), ToFloat2(positions[c])) > 0f)
                    (b, c) = (c, b);

                result[i] = a;
                result[i + 1] = b;
                result[i + 2] = c;
            }
            return result;
        }

        private static float2 ToFloat2(Vector3 value) => new(value.x, value.y);

        /// <summary> Facing -Z, the side the flipped winding presents and the side a 2D camera looks
        /// from. Every shape is flat in XY, so there is nothing per-vertex to compute. </summary>
        private static Vector3[] BuildFlatNormals(int vertexCount)
        {
            var normals = new Vector3[vertexCount];
            for (var i = 0; i < vertexCount; i++)
                normals[i] = new Vector3(0f, 0f, -1f);
            return normals;
        }

        /// <summary> +X, with the binormal sign that keeps the TBN basis right-handed against the
        /// -Z normal above - flip one and the other has to follow. </summary>
        private static Vector4[] BuildFlatTangents(int vertexCount)
        {
            var tangents = new Vector4[vertexCount];
            for (var i = 0; i < vertexCount; i++)
                tangents[i] = new Vector4(1f, 0f, 0f, -1f);
            return tangents;
        }

        /// <summary> The shape shader's own texture coordinate, materialized into a vertex channel -
        /// see the block above CreateMesh. </summary>
        private static Vector2[] BuildBoundingBoxUV(IReadOnlyList<Vector3> positions)
        {
            var uv = new Vector2[positions.Count];
            for (var i = 0; i < positions.Count; i++)
                uv[i] = new Vector2(positions[i].x + 0.5f, positions[i].y + 0.5f);
            return uv;
        }

        // NOT applied to any rendered or collided geometry - see the header. Its one caller is the
        // baker's atlas-coverage measurement, which needs to line the artwork up against the mesh in
        // cell space and is a diagnostic rather than a transform of the data.

        /// <summary>
        /// Offset and uniform scale that would put a shape's authored geometry inside [-0.5, 0.5],
        /// centred on its own bounding box. Scale is 1 unless the shape is genuinely wider or taller
        /// than the box, which none of the shipped ones are.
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
