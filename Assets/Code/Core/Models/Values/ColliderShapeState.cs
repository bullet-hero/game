using System;
using System.Runtime.InteropServices;
using BHSDK.Models.Enum.Values;
using BHSDK.Models.Interfaces.Values;
using BHSDK.Models.Values.Shapes;
using UnityEngine;
using UnityEngine.LowLevelPhysics2D;

// ReSharper disable InconsistentNaming

namespace Core.Models.Values
{
    [Serializable]
    [StructLayout(LayoutKind.Sequential, Size = ByteSize, Pack = BytePack)]
    public struct ColliderShapeState
    {
        // size = 32 bytes, elements size = 25 bytes, padding = 7 bytes
        public const int ByteSize = 32;
        public const int BytePack = 32;
        
        public float Value1; // 4 bytes
        public float Value2; // 4 bytes
        public float Value3; // 4 bytes
        public float Value4; // 4 bytes
        public float Value5; // 4 bytes
        public float Value6; // 4 bytes
        public ColliderShapeType Type; // 1 byte

        public ColliderShapeState(IColliderShape shape)
        {
            Type = shape.GetModelType();
            switch (Type)
            {
                case ColliderShapeType.Circle:
                {
                    var circle = (CircleColliderShape)shape;
                    Value1 = circle.Center.X;
                    Value2 = circle.Center.Y;
                    Value3 = circle.Radius;
                    Value4 = 0f;
                    Value5 = 0f;
                    Value6 = 0f;
                    break;
                }
                case ColliderShapeType.Rectangle:
                {
                    var rectangle = (RectangleColliderShape)shape;
                    Value1 = rectangle.Center.X;
                    Value2 = rectangle.Center.Y;
                    Value3 = rectangle.Width;
                    Value4 = rectangle.Height;
                    Value5 = rectangle.Angle;
                    Value6 = 0f;
                    break;
                }
                case ColliderShapeType.Triangle:
                {
                    var triangle = (TriangleColliderShape)shape;
                    Value1 = triangle.Point1.X;
                    Value2 = triangle.Point1.Y;
                    Value3 = triangle.Point2.X;
                    Value4 = triangle.Point2.Y;
                    Value5 = triangle.Point3.X;
                    Value6 = triangle.Point3.Y;
                    break;
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }

        public static ColliderShapeState CreateCircle(float x, float y, float radius)
        {
            return new ColliderShapeState
            {
                Type = ColliderShapeType.Circle,
                Value1 = x, Value2 = y,
                Value3 = radius, Value4 = 0f,
                Value5 = 0f, Value6 = 0f,
            };
        }
        public static ColliderShapeState CreateRectangle(float x, float y, float width, float height, float angle)
        {
            return new ColliderShapeState
            {
                Type = ColliderShapeType.Rectangle,
                Value1 = x, Value2 = y,
                Value3 = width, Value4 = height,
                Value5 = angle, Value6 = 0f,
            };
        }
        public static ColliderShapeState CreateTriangle(float x1, float y1, float x2, float y2, float x3, float y3)
        {
            return new ColliderShapeState
            {
                Type = ColliderShapeType.Triangle,
                Value1 = x1, Value2 = y1,
                Value3 = x2, Value4 = y2,
                Value5 = x3, Value6 = y3,
            };
        }
        public static ColliderShapeState CreateTriangle(Vector2 point1, Vector2 point2, Vector2 point3)
        {
            return new ColliderShapeState
            {
                Type = ColliderShapeType.Triangle,
                Value1 = point1.x, Value2 = point1.y,
                Value3 = point2.x, Value4 = point2.y,
                Value5 = point3.x, Value6 = point3.y,
            };
        }

        public PolygonGeometry ToPolygon()
        {
            Span<Vector2> data = stackalloc Vector2[3];
            data[0] = new Vector2(Value1, Value2);
            data[1] = new Vector2(Value3, Value4);
            data[2] = new Vector2(Value5, Value6);
            return PolygonGeometry.Create(data);
        }
    }
}