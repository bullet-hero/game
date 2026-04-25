using System;
using System.Runtime.InteropServices;
using BHSDK.Models.Enum.Values;
using BHSDK.Models.Interfaces.Values;
using BHSDK.Models.Values.Shapes;
using vertoker.CollisionDetection2D;

namespace Core.Models.Values.Collision
{
    [StructLayout(LayoutKind.Sequential, Size = ByteSize, Pack = BytePack)]
    public struct ShapeState
    {
        // size = 28 bytes, elements size = 25 bytes, padding = 3 bytes
        public const int ByteSize = 28;
        public const int BytePack = 4;
        
        public float Value1; // 4 bytes
        public float Value2; // 4 bytes
        public float Value3; // 4 bytes
        public float Value4; // 4 bytes
        public float Value5; // 4 bytes
        public float Value6; // 4 bytes
        public ShapeType Type; // 1 byte

        public ShapeState(ICollisionShape shape)
        {
            Type = shape.GetModelType();
            switch (Type)
            {
                case ShapeType.Point:
                {
                    var point = (PointCollisionShape)shape;
                    Value1 = point.Value.X;
                    Value2 = point.Value.Y;
                    Value3 = 0f;
                    Value4 = 0f;
                    Value5 = 0f;
                    Value6 = 0f;
                    break;
                }
                case ShapeType.Line:
                {
                    var line = (LineCollisionShape)shape;
                    Value1 = line.Point1.X;
                    Value2 = line.Point1.Y;
                    Value3 = line.Point2.X;
                    Value4 = line.Point2.Y;
                    Value5 = 0f;
                    Value6 = 0f;
                    break;
                }
                case ShapeType.Circle:
                {
                    var circle = (CircleCollisionShape)shape;
                    Value1 = circle.Center.X;
                    Value2 = circle.Center.Y;
                    Value3 = circle.Radius;
                    Value4 = 0f;
                    Value5 = 0f;
                    Value6 = 0f;
                    break;
                }
                case ShapeType.Rectangle:
                {
                    var rectangle = (RectangleCollisionShape)shape;
                    Value1 = rectangle.Center.X;
                    Value2 = rectangle.Center.Y;
                    Value3 = rectangle.Width;
                    Value4 = rectangle.Height;
                    Value5 = 0f;
                    Value6 = 0f;
                    break;
                }
                case ShapeType.Triangle:
                {
                    var triangle = (TriangleCollisionShape)shape;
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
    }
}