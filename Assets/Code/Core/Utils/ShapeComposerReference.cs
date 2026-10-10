using System.Collections.Generic;
using BH.Core.Models.States;
using UnityEngine;

namespace BH.Core.Utils
{
    // A second opinion, not part of the bake: a boolean solver in the write path would turn a disagreement
    // into a silent correction. Built at TWICE the size, scaled down. A COARSE oracle: Core/CLAUDE.md,
    // "GENERATED".

    /// <summary> Rebuilds circle-family shapes through the physics composer, for comparison. </summary>
    public static class ShapeComposerReference
    {
        // HALF is the only stride that behaves: every radius lands on the same 96.0% of the true disc, and
        // below about 0.02 the composer returns no polygons. A constant ratio is the whole requirement.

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
