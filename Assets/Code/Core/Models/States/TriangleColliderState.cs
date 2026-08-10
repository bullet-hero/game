using System;
using BH.SDK.Models.Values;
using Unity.Mathematics;
using UnityEngine;

using UnityEngine.Serialization;

namespace BH.Core.Models.States
{
    [Serializable]
    public struct TriangleColliderState
    {
        [FormerlySerializedAs("Point1")]
        public float2 point1;
        [FormerlySerializedAs("Point2")]
        public float2 point2;
        [FormerlySerializedAs("Point3")]
        public float2 point3;

        public TriangleColliderState(float2 point1, float2 point2, float2 point3)
        {
            this.point1 = point1;
            this.point2 = point2;
            this.point3 = point3;
        }
        public TriangleColliderState(float x1, float y1, float x2, float y2, float x3, float y3)
        {
            point1 = new float2(x1, y1);
            point2 = new float2(x2, y2);
            point3 = new float2(x3, y3);
        }
        public TriangleColliderState(TriangleCollider triangle)
        {
            point1 = new float2(triangle.Point1.X, triangle.Point1.Y);
            point2 = new float2(triangle.Point2.X, triangle.Point2.Y);
            point3 = new float2(triangle.Point3.X, triangle.Point3.Y);
        }

        public Unity.U2D.Physics.PolygonGeometry ToPolygon()
        {
            Span<Vector2> data = stackalloc Vector2[3]
                { point1, point2, point3, };
            return Unity.U2D.Physics.PolygonGeometry.Create(data);
        }
    }
}