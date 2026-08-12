using System.Collections.Generic;
using System.Linq;
using BH.Core.Models.Scriptables;
using BH.Core.Models.States;
using BH.Core.Utils;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Core.Tests
{
    // Pins the one property the whole shape path rests on: a preset's coordinates are handed to
    // every consumer UNCHANGED. Rendering and collision agree because they read the same numbers,
    // not because two call sites remember to apply the same transform.
    //
    // This exists because the opposite was tried and shipped: Triangles briefly re-centred each
    // preset on its own bounding box to match a mesh that did the same. It moved all 18 _F wedges
    // and CroppedArrow off the points they were authored against - immediately visible against the
    // reference values in the TestCollision scene, and invisible in every unit test at the time.

    public class CompositeShapeScriptableTests
    {
        // An off-centre wedge, shaped like the _F family: it occupies one corner of the box and
        // deliberately does not straddle the origin. Re-centring is a no-op on a symmetric shape,
        // so a symmetric fixture would pass either way and prove nothing.
        private static readonly float2 P0 = new(0f, 0f);
        private static readonly float2 P1 = new(0.5f, 0f);
        private static readonly float2 P2 = new(0.5f, 0.5f);

        // Reaches past the box on one side, like the 31 odd-vertex presets (Triangle hits 0.577).
        private static readonly float2 Q0 = new(-0.5f, -0.2887f);
        private static readonly float2 Q1 = new(0.5f, -0.2887f);
        private static readonly float2 Q2 = new(0f, 0.5774f);

        private static CompositeShapeScriptable Make(params float2[] points)
        {
            var asset = ScriptableObject.CreateInstance<CompositeShapeScriptable>();
            asset.SetTriangles(new List<TriangleShapeState>
            {
                new(points[0], points[1], points[2]),
            });
            return asset;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Triangles_OffCentreShape_KeepsAuthoredCoordinates()
        {
            var asset = Make(P0, P1, P2);

            var triangles = asset.Triangles;

            Assert.AreEqual(1, triangles.Count);
            CollectionAssert.AreEquivalent(new[] { P0, P1, P2 },
                new[] { triangles[0].point1, triangles[0].point2, triangles[0].point3 });

            Object.DestroyImmediate(asset);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Triangles_ShapeReachingPastTheBox_IsNotPulledIn()
        {
            var asset = Make(Q0, Q1, Q2);

            var maxY = asset.Triangles
                .SelectMany(t => new[] { t.point1.y, t.point2.y, t.point3.y })
                .Max();

            Assert.Greater(maxY, 0.5f, "a preset is allowed past the box and must stay there");
            Assert.AreEqual(0.5774f, maxY, 1e-4f);

            Object.DestroyImmediate(asset);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Triangles_AgreeWithTheStoredVertices()
        {
            var asset = Make(P0, P1, P2);

            // Vertices/Indices are what the baker turns into a mesh, Triangles is what collision
            // reads. Expanding one has to reproduce the other exactly, or the hitbox and the pixels
            // describe different shapes.
            var expanded = new List<TriangleShapeState>();
            ShapeMeshUtils.ExpandTriangles(asset.Vertices, asset.Indices, expanded);

            Assert.AreEqual(asset.Triangles.Count, expanded.Count);
            for (var i = 0; i < expanded.Count; i++)
            {
                Assert.AreEqual(asset.Triangles[i].point1, expanded[i].point1);
                Assert.AreEqual(asset.Triangles[i].point2, expanded[i].point2);
                Assert.AreEqual(asset.Triangles[i].point3, expanded[i].point3);
            }

            Object.DestroyImmediate(asset);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CreateMesh_KeepsAuthoredCoordinatesAndMeasuresItsBounds()
        {
            var asset = Make(Q0, Q1, Q2);

            var mesh = ShapeMeshUtils.CreateMesh(asset.Vertices, asset.Indices, "test");

            // Same coordinates the collision soup got.
            var meshMaxY = mesh.vertices.Max(v => v.y);
            var soupMaxY = asset.Triangles
                .SelectMany(t => new[] { t.point1.y, t.point2.y, t.point3.y })
                .Max();
            Assert.AreEqual(soupMaxY, meshMaxY, 1e-5f);

            // Bounds are measured, not assumed to be the unit box - a hardcoded 1x1 would claim this
            // shape is smaller than it is, and ShapeMeshBaker folds these into the union bounds every
            // render prototype gets. Too-small bounds make objects vanish near the frustum edge.
            Assert.GreaterOrEqual(mesh.bounds.max.y, soupMaxY - 1e-5f);

            Object.DestroyImmediate(mesh);
            Object.DestroyImmediate(asset);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SetTriangles_WeldsSharedCorners()
        {
            var asset = ScriptableObject.CreateInstance<CompositeShapeScriptable>();
            asset.SetTriangles(new List<TriangleShapeState>
            {
                new(P0, P1, P2),
                new(P0, P2, new float2(0f, 0.5f)),
            });

            Assert.AreEqual(4, asset.Vertices.Count, "P0 and P2 are shared, not duplicated");
            Assert.AreEqual(6, asset.Indices.Count);

            Object.DestroyImmediate(asset);
        }
    }
}
