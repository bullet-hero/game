using System;
using System.Runtime.InteropServices;
using BHSDK.Models.Values;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.LowLevelPhysics2D;

namespace Core.Models.Values
{
    [Serializable]
    [StructLayout(LayoutKind.Sequential, Size = ByteSize, Pack = BytePack)]
    public struct ColliderTriangleState
    {
        // size = 32 bytes, elements size = 24 bytes, padding = 8 bytes
        public const int ByteSize = 32;
        public const int BytePack = 32;
        
        public float2 Point1; // 8 bytes
        public float2 Point2; // 8 bytes
        public float2 Point3; // 8 bytes

        public ColliderTriangleState(float2 point1, float2 point2, float2 point3)
        {
            Point1 = point1;
            Point2 = point2;
            Point3 = point3;
        }
        public ColliderTriangleState(float x1, float y1, float x2, float y2, float x3, float y3)
        {
            Point1 = new float2(x1, y1);
            Point2 = new float2(x2, y2);
            Point3 = new float2(x3, y3);
        }
        public ColliderTriangleState(TriangleColliderShape triangle)
        {
            Point1 = new float2(triangle.Point1.X, triangle.Point1.Y);
            Point2 = new float2(triangle.Point2.X, triangle.Point2.Y);
            Point3 = new float2(triangle.Point3.X, triangle.Point3.Y);
        }

        public PolygonGeometry ToPolygon()
        {
            Span<Vector2> data = stackalloc Vector2[3]
                { Point1, Point2, Point3, };
            return PolygonGeometry.Create(data);
        }
    }
}