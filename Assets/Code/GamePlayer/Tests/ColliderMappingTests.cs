using BH.Core.Models.States;
using BH.GamePlayer.Utils;
using BH.SDK;
using BH.Shared;
using BH.SDK.Transforms;
using NUnit.Framework;
using Unity.Mathematics;

namespace BH.GamePlayer.Tests
{
    // The contract this file guards: a collider triangle and the rendered mesh of the same shape go
    // through ONE mapping. They did not always - the narrowphase scaled by `scale` alone and used
    // `position` (the pivot point) as the shape's centre, so every object with a non-default Size or
    // Pivot had a hitbox somewhere other than its own art. Nothing reported it: the AABB broadphase
    // agreed with the renderer, so the mismatch only ever showed as a bullet that missed.
    //
    // The comparison is against GetRootMatrix itself rather than against a hand-written expectation,
    // because the renderer is the side that defines where a shape IS. If either mapping changes and
    // the other does not, this fails - which is the whole point.

    public class ColliderMappingTests
    {
        private const float Epsilon = 1e-4f;

        private static readonly float2[] Vertices =
        {
            new(-0.5f, -0.5f),
            new(0.5f, -0.5f),
            new(0f, 0.5f),
            // Outside [-0.5, 0.5] on purpose. No shape the game SHIPS reaches past its own rect any
            // more - the built-in library is AABB-centred and audited for it - but the mapping this
            // pins must not care where a vertex sits, and a hand-written level file is not obliged
            // to be sane.
            new(-0.58f, 0.31f),
        };

        private static RectTransform2D[] Transforms()
        {
            return new[]
            {
                RectTransform2D.Default,
                new RectTransform2D(new float2(3f, -2f), 0f, defaults.rotation, new float2(4f, 4f), defaults.scale,
                    defaults.anchor_min, defaults.anchor_max, defaults.pivot),
                new RectTransform2D(new float2(-1f, 5f), 0f, math.radians(37f), new float2(2f, 7f), new float2(1.5f, 0.5f),
                    defaults.anchor_min, defaults.anchor_max, defaults.pivot),
                new RectTransform2D(new float2(0.5f, 0.5f), 0f, math.radians(-120f), new float2(3f, 3f), new float2(2f, 2f),
                    defaults.anchor_min, defaults.anchor_max, new float2(0f, 1f)),
                new RectTransform2D(new float2(-4f, 0f), 0f, math.radians(90f), new float2(5f, 1f), new float2(-1f, 1f),
                    defaults.anchor_min, defaults.anchor_max, new float2(0.25f, 0.75f)),
            };
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void LocalToGlobal_MatchesRenderMatrix()
        {
            foreach (var transform in Transforms())
            {
                var matrix = transform.GetRootMatrix();
                var triangle = new TriangleShapeState(Vertices[0], Vertices[1], Vertices[2]);
                var mapped = transform.LocalToGlobal(triangle);

                AssertSamePoint(matrix, Vertices[0], mapped.point1);
                AssertSamePoint(matrix, Vertices[1], mapped.point2);
                AssertSamePoint(matrix, Vertices[2], mapped.point3);
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void LocalToGlobal_HandlesVertexOutsideUnitRect()
        {
            foreach (var transform in Transforms())
            {
                var matrix = transform.GetRootMatrix();
                var triangle = new TriangleShapeState(Vertices[3], Vertices[3], Vertices[3]);
                var mapped = transform.LocalToGlobal(triangle);

                AssertSamePoint(matrix, Vertices[3], mapped.point1);
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void LocalToGlobalFast_MatchesLocalToGlobal()
        {
            foreach (var transform in Transforms())
            {
                var triangle = new TriangleShapeState(Vertices[0], Vertices[1], Vertices[2]);
                var slow = transform.LocalToGlobal(triangle);

                math.sincos(transform.rotation, out var sin, out var cos);
                var fast = transform.LocalToGlobalFast(triangle, sin, cos);

                Assert.AreEqual(slow.point1.x, fast.point1.x, Epsilon);
                Assert.AreEqual(slow.point1.y, fast.point1.y, Epsilon);
                Assert.AreEqual(slow.point2.x, fast.point2.x, Epsilon);
                Assert.AreEqual(slow.point2.y, fast.point2.y, Epsilon);
                Assert.AreEqual(slow.point3.x, fast.point3.x, Epsilon);
                Assert.AreEqual(slow.point3.y, fast.point3.y, Epsilon);
            }
        }

        // The regression in gameplay terms: a 4x4 object drawn as a square used to be hit only within
        // the middle 1x1 of it, because `size` never reached the triangles.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void LocalToGlobal_SizeReachesTheTriangles()
        {
            var transform = new RectTransform2D(float2.zero, 0f, defaults.rotation, new float2(4f, 4f),
                defaults.scale, defaults.anchor_min, defaults.anchor_max, defaults.pivot);

            var triangle = new TriangleShapeState(new float2(-0.5f, -0.5f), new float2(0.5f, -0.5f), new float2(0.5f, 0.5f));
            var mapped = transform.LocalToGlobal(triangle);

            Assert.AreEqual(-2f, mapped.point1.x, Epsilon);
            Assert.AreEqual(-2f, mapped.point1.y, Epsilon);
            Assert.AreEqual(2f, mapped.point3.x, Epsilon);
            Assert.AreEqual(2f, mapped.point3.y, Epsilon);
        }

        // A pivot in a corner moves the drawn shape off the object's own position, and the collider
        // has to follow it there.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void LocalToGlobal_PivotOffsetsTheCollider()
        {
            var transform = new RectTransform2D(float2.zero, 0f, defaults.rotation, new float2(2f, 2f),
                defaults.scale, defaults.anchor_min, defaults.anchor_max, float2.zero);

            var triangle = new TriangleShapeState(float2.zero, float2.zero, float2.zero);
            var mapped = transform.LocalToGlobal(triangle);

            // pivot (0,0) puts the rect's own centre a half-size up and to the right of `position`
            Assert.AreEqual(1f, mapped.point1.x, Epsilon);
            Assert.AreEqual(1f, mapped.point1.y, Epsilon);
        }

        private static void AssertSamePoint(float4x4 matrix, float2 local, float2 actual)
        {
            var expected = math.mul(matrix, new float4(local.x, local.y, 0f, 1f));
            Assert.AreEqual(expected.x, actual.x, Epsilon);
            Assert.AreEqual(expected.y, actual.y, Epsilon);
        }
    }
}
