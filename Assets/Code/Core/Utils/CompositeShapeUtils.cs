using System;
using System.Collections.Generic;
using System.Text;
using BH.Core.Models.States;
using Unity.Collections;
using UnityEngine;


namespace BH.Core.Utils
{
    public static class CompositeShapeUtils
    {
        public static List<TriangleShapeState> CreateCompositeShape(ColliderConstructor<Unity.U2D.Physics.PhysicsComposer> constructor)
        {
            return CreateCompositeShape(constructor, new Vector2(1f, 1f));
        }
        public static List<TriangleShapeState> CreateCompositeShape(ColliderConstructor<Unity.U2D.Physics.PhysicsComposer> constructor, Vector2 vertexScale)
        {
            var composer = Unity.U2D.Physics.PhysicsComposer.Create();

            try
            {
                constructor(ref composer);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }

            // Not printed: the only caller is a parameterized test, so it would be thousands of lines.
            var nativeResult = composer.CreatePolygonGeometry(vertexScale);

            var result = ConvertToShapeStates(nativeResult);
            
            nativeResult.Dispose();
            composer.Dispose();
            return result;
        }

        public static List<TriangleShapeState> ConvertToShapeStates(NativeArray<Unity.U2D.Physics.PolygonGeometry> polygons)
        {
            var result = new List<TriangleShapeState>(polygons.Length * 3);
            
            // A fan for any convex piece size: a fixed-size switch would silently drop larger pieces.
            foreach (var polygon in polygons)
            {
                for (var i = 1; i + 1 < polygon.count; i++)
                    AddTriangle(polygon.vertices, i, i + 1, 0);
            }

            return result;
            
            void AddTriangle(Unity.U2D.Physics.PhysicsShape.ShapeArray vertices, int index1, int index2, int index3)
            {
                var point1 = vertices[index1];
                var point2 = vertices[index2];
                var point3 = vertices[index3];

                // Always counter-clockwise: the triangles become a render mesh and a back-face is culled.
                // Every _T ring (NOT operation) reverses its inner loop, so half the outline would vanish.
                if (ShapeMeshUtils.SignedDoubleArea(point1, point2, point3) < 0f)
                    (point2, point3) = (point3, point2);

                result.Add(new TriangleShapeState(point1, point2, point3));
            }
        }

        public static void Print(NativeArray<Unity.U2D.Physics.PolygonGeometry> polygons)
        {
            for (var i = 0; i < polygons.Length; i++)
            {
                var polygon = polygons[i];
                Debug.Log($"Polygon_{i} {polygon.count}: {ToString(polygon.vertices, polygon.count)}");
            }
            Debug.Log($"Total polygons: {polygons.Length}");
        }
        public static string ToString(Unity.U2D.Physics.PhysicsShape.ShapeArray array, int length)
        {
            var builder = new StringBuilder();
            for (var i = 0; i < length; i++)
            {
                builder.Append(array[i].ToString());
                if (i < length - 1) builder.Append(", ");
            }
            return builder.ToString();
        }
        
        public delegate void ColliderConstructor<T>(ref T obj);
    }
}