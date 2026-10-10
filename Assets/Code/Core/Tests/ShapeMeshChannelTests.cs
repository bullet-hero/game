using System.Collections.Generic;
using BH.Core.Utils;
using BH.SDK.Models.Values;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Core.Tests
{
    // Channels past POSITION serve consumers that cannot supply them (a VFX mesh output). The UV is the
    // shader's literal formula, unnormalized: the 31 presets past [-0.5, 0.5] sample past [0, 1] too.

    public class ShapeMeshChannelTests
    {
        // Reaches past the box on one side, like Triangle (0.577).
        private static readonly float2 P0 = new(-0.5f, -0.2887f);
        private static readonly float2 P1 = new(0.5f, -0.2887f);
        private static readonly float2 P2 = new(0f, 0.5774f);

        private static readonly int[] Indices = { 0, 1, 2 };

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CreateMesh_WritesBoundingBoxUV()
        {
            var vertices = new List<float2> { P0, P1, P2 };
            var mesh = ShapeMeshUtils.CreateMesh(vertices, Indices, "test");

            try
            {
                var uv = mesh.uv;
                Assert.AreEqual(vertices.Count, uv.Length, "one UV per vertex, or Unity drops the channel");

                for (var i = 0; i < vertices.Count; i++)
                {
                    Assert.AreEqual(vertices[i].x + 0.5f, uv[i].x, 1e-5f, $"vertex {i} x");
                    Assert.AreEqual(vertices[i].y + 0.5f, uv[i].y, 1e-5f, $"vertex {i} y");
                }
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        // Normal and tangent: a particle system handed a mesh without them rendered nothing, silently.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CreateMesh_WritesFlatNormalsAndTangents()
        {
            var vertices = new List<float2> { P0, P1, P2 };
            var mesh = ShapeMeshUtils.CreateMesh(vertices, Indices, "test");

            try
            {
                var normals = mesh.normals;
                var tangents = mesh.tangents;
                Assert.AreEqual(vertices.Count, normals.Length, "one normal per vertex");
                Assert.AreEqual(vertices.Count, tangents.Length, "one tangent per vertex");

                for (var i = 0; i < vertices.Count; i++)
                {
                    // -Z, the face the flipped winding presents - see CreateMesh's own note.
                    Assert.AreEqual(new Vector3(0f, 0f, -1f), normals[i], $"vertex {i} normal");
                    Assert.AreEqual(new Vector4(1f, 0f, 0f, -1f), tangents[i], $"vertex {i} tangent");
                }
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        // Authored geometry is counter-clockwise, Unity's front face is clockwise, and both shape materials
        // set _Cull Off, so only a plain MeshRenderer or a VFX mesh output exposes it (drew nothing).

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CreateMesh_EmitsClockwiseTriangles_WhicheverWayTheSourceIsWound()
        {
            var counterClockwise = new List<float2> { P0, P1, P2 };
            AssertAllClockwise(counterClockwise, Indices);

            // Same triangle, authored the other way round: the flip is by measured sign, not blind,
            // so a source that already faces the camera must not be turned away from it.
            var clockwise = new List<float2> { P0, P2, P1 };
            AssertAllClockwise(clockwise, Indices);
        }

        private static void AssertAllClockwise(List<float2> vertices, int[] indices)
        {
            var mesh = ShapeMeshUtils.CreateMesh(vertices, indices, "test");

            try
            {
                var positions = mesh.vertices;
                var triangles = mesh.triangles;

                for (var i = 0; i + 2 < triangles.Length; i += 3)
                {
                    var a = positions[triangles[i]];
                    var b = positions[triangles[i + 1]];
                    var c = positions[triangles[i + 2]];
                    var area = (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y);

                    Assert.Less(area, 0f, $"triangle {i / 3} is not clockwise - it would be culled");
                }
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        // The SDK overload feeds level-authored shapes, which reach the same VFX graph through the
        // same registry - so it cannot be the one path that skips the channel.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CreateMesh_UserDefinedOverload_WritesTheSameUV()
        {
            var vertices = new List<Vector2Value>
            {
                new(P0.x, P0.y),
                new(P1.x, P1.y),
                new(P2.x, P2.y),
            };
            var mesh = ShapeMeshUtils.CreateMesh(vertices, Indices, "test");

            try
            {
                var uv = mesh.uv;
                Assert.AreEqual(vertices.Count, uv.Length);

                for (var i = 0; i < vertices.Count; i++)
                {
                    Assert.AreEqual(vertices[i].X + 0.5f, uv[i].x, 1e-5f, $"vertex {i} x");
                    Assert.AreEqual(vertices[i].Y + 0.5f, uv[i].y, 1e-5f, $"vertex {i} y");
                }
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        // ShapeMeshRegistry.EmptyMesh must be a real mesh (SetMesh throws on null) that keeps every channel.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CreateMesh_CoincidentVertices_StaysAValidZeroAreaMesh()
        {
            var vertices = new List<float2> { float2.zero, float2.zero, float2.zero };
            var mesh = ShapeMeshUtils.CreateMesh(vertices, Indices, "empty");

            try
            {
                Assert.AreEqual(3, mesh.vertexCount, "the vertex buffer has to be real");
                Assert.AreEqual(3, mesh.triangles.Length, "so does the index buffer");
                Assert.AreEqual(3, mesh.uv.Length, "a dropped channel is what a mesh output notices");
                Assert.AreEqual(3, mesh.normals.Length);
                Assert.AreEqual(3, mesh.tangents.Length);

                Assert.AreEqual(0f, ShapeMeshUtils.SignedDoubleArea(vertices[0], vertices[1], vertices[2]),
                    1e-6f, "zero area is the whole point - no fragment may ever be shaded");
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }
    }
}
