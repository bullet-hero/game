using System.Collections.Generic;
using BH.Core.Models.States;
using UnityEngine;

namespace BH.Core.Utils
{
    // A SECOND OPINION, and nothing else. The built-in shapes used to be assembled by hand through
    // Unity.U2D.Physics.PhysicsComposer in a scene and pasted into assets; they are generated from
    // parameters now (BH.SDK.Services.Shapes.ShapeCatalogService), which is engine-agnostic,
    // testable outside Unity and the only thing the bake reads. This file rebuilds a handful of the
    // same shapes the OLD way so a test can compare the two.
    //
    // It is deliberately NOT part of the bake. The generator is expected to be right on its own -
    // wiring a boolean solver into the write path would make every regeneration depend on a physics
    // package, and would turn a disagreement into a silent correction instead of a failing test.
    //
    // It also exists so the test assembly does not have to name Unity.U2D.Physics types itself: the
    // reference is already Core's, and keeping it here means adding this check costs no assembly
    // reference anywhere.
    //
    // Built at TWICE the authored size and scaled down on the way out, which is what the hand
    // authoring did.
    //
    // IT IS A COARSE ORACLE, and the tests that read it are written around measured numbers rather
    // than around hope. Its circle is an inscribed polygon covering 96.0% of the true disc; that
    // figure is constant across radii only at the stride below, and the whole reason the stride is
    // what it is. See ShapeCatalogPhysicsParityTests for what that costs in tolerance.

    /// <summary> Rebuilds circle-family shapes through the physics composer, for comparison. </summary>
    public static class ShapeComposerReference
    {
        // HALF, AND IT IS THE ONLY VALUE THAT BEHAVES. This reads like a coarse setting and is the
        // opposite: measured across radii 0.5 / 0.375 / 0.25 / 0.2, a stride of 0.5 approximates
        // every one of them at the SAME 96.0% of the true disc, while the 0.06 the shapes were once
        // hand-authored at wanders between 99.0% and 63.5% depending on radius alone. Below about
        // 0.02 the composer returns nothing at all - zero polygons - so the parameter is plainly not
        // the chord length its name suggests, and smaller is not finer.
        //
        // A constant ratio is the whole requirement here: a reference whose error depends on the
        // shape being measured cannot say whether two implementations agree.

        /// <summary> How finely the composer approximates a curve. </summary>
        public const float CurveStride = 0.5f;

        private const float BuildScale = 2f;

        /// <summary>
        /// A circle, a ring, a sector of either, or the sector of the box left over once one of
        /// those is taken out of it. Radii are in authored units; an inner radius of zero means
        /// filled. <paramref name="sliceDenominator"/> is 1, 2, 4 or 8.
        /// </summary>
        public static List<TriangleShapeState> Build(float outerRadius, float innerRadius,
            int sliceDenominator, bool invert, float stride = CurveStride)
        {
            var outer = outerRadius * BuildScale;
            var inner = innerRadius * BuildScale;
            var half = 0.5f * BuildScale;

            return CompositeShapeUtils.CreateCompositeShape(
                (ref Unity.U2D.Physics.PhysicsComposer composer) =>
                {
                    var identity = Unity.U2D.Physics.PhysicsTransform.identity;

                    if (!invert)
                    {
                        Add(ref composer, Circle(outer), Unity.U2D.Physics.PhysicsComposer.Operation.OR, stride);
                        if (inner > 0f)
                            Add(ref composer, Circle(inner), Unity.U2D.Physics.PhysicsComposer.Operation.NOT, stride);
                    }
                    else
                    {
                        // The box first, the shape out of it, and then - for a ring - the hole in
                        // the middle put back, because inverting a ring leaves two pieces.
                        composer.AddLayer(Unity.U2D.Physics.PolygonGeometry.CreateBox(
                                new Vector2(half * 2f, half * 2f), 0f, identity), identity,
                            Unity.U2D.Physics.PhysicsComposer.Operation.OR, 0, stride);
                        Add(ref composer, Circle(outer), Unity.U2D.Physics.PhysicsComposer.Operation.NOT, stride);
                        if (inner > 0f)
                            Add(ref composer, Circle(inner), Unity.U2D.Physics.PhysicsComposer.Operation.OR, stride);
                    }

                    // The sector cuts come last so they clip whatever the branches above produced,
                    // and they are the box's own axes: the left half, then the bottom half, then
                    // everything below the 45 degree diagonal.
                    if (sliceDenominator >= 2)
                        composer.AddLayer(Unity.U2D.Physics.PolygonGeometry.CreateBox(
                                new Vector2(half, half * 2f), 0f,
                                new Unity.U2D.Physics.PhysicsTransform(new Vector2(-half * 0.5f, 0f))),
                            identity, Unity.U2D.Physics.PhysicsComposer.Operation.NOT, 0, stride);

                    if (sliceDenominator >= 4)
                        composer.AddLayer(Unity.U2D.Physics.PolygonGeometry.CreateBox(
                                new Vector2(half * 2f, half), 0f,
                                new Unity.U2D.Physics.PhysicsTransform(new Vector2(0f, -half * 0.5f))),
                            identity, Unity.U2D.Physics.PhysicsComposer.Operation.NOT, 0, stride);

                    if (sliceDenominator >= 8)
                        composer.AddLayer(Unity.U2D.Physics.PolygonGeometry.Create(new[]
                            {
                                new Vector2(-half, -half),
                                new Vector2(half, -half),
                                new Vector2(half, half),
                            }), identity,
                            Unity.U2D.Physics.PhysicsComposer.Operation.NOT, 0, stride);
                },
                new Vector2(1f / BuildScale, 1f / BuildScale));
        }

        private static Unity.U2D.Physics.CircleGeometry Circle(float radius)
            => Unity.U2D.Physics.CircleGeometry.Create(radius, Vector2.zero);

        private static void Add(ref Unity.U2D.Physics.PhysicsComposer composer,
            Unity.U2D.Physics.CircleGeometry geometry,
            Unity.U2D.Physics.PhysicsComposer.Operation operation, float stride)
            => composer.AddLayer(geometry, Unity.U2D.Physics.PhysicsTransform.identity,
                operation, 0, stride);

        /// <summary> Total area of a triangle soup. </summary>
        public static float GetArea(IReadOnlyList<TriangleShapeState> triangles)
        {
            var area = 0f;
            foreach (var triangle in triangles)
            {
                var a = triangle.point1;
                var b = triangle.point2;
                var c = triangle.point3;
                area += Mathf.Abs((b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y)) * 0.5f;
            }
            return area;
        }
    }
}
