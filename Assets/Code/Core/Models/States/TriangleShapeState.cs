using System;
using Unity.Mathematics;
using UnityEngine;

using UnityEngine.Serialization;

namespace BH.Core.Models.States
{
    // The one triangle type in the project. The SDK stores shapes INDEXED (vertices + indices) and
    // has no triangle type of its own, so the soup only ever exists on this side, expanded on read
    // by ShapeMeshUtils.ExpandTriangles - which is what keeps the vendored collision package seeing
    // exactly the layout it always got.

    /// <summary> One triangle of a shape, in the object's local rect space. </summary>
    [Serializable]
    public struct TriangleShapeState
    {
        [FormerlySerializedAs("Point1")]
        public float2 point1;
        [FormerlySerializedAs("Point2")]
        public float2 point2;
        [FormerlySerializedAs("Point3")]
        public float2 point3;

        public TriangleShapeState(float2 point1, float2 point2, float2 point3)
        {
            this.point1 = point1;
            this.point2 = point2;
            this.point3 = point3;
        }
        public TriangleShapeState(float x1, float y1, float x2, float y2, float x3, float y3)
        {
            point1 = new float2(x1, y1);
            point2 = new float2(x2, y2);
            point3 = new float2(x3, y3);
        }
        public Unity.U2D.Physics.PolygonGeometry ToPolygon()
        {
            Span<Vector2> data = stackalloc Vector2[3]
                { point1, point2, point3, };
            return Unity.U2D.Physics.PolygonGeometry.Create(data);
        }
    }
}