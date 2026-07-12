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
        public static List<TriangleColliderState> CreateCompositeShape(ColliderConstructor<Unity.U2D.Physics.PhysicsComposer> constructor)
        {
            return CreateCompositeShape(constructor, new Vector2(1f, 1f));
        }
        public static List<TriangleColliderState> CreateCompositeShape(ColliderConstructor<Unity.U2D.Physics.PhysicsComposer> constructor, Vector2 vertexScale)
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

            var nativeResult = composer.CreatePolygonGeometry(vertexScale);
            Print(nativeResult);
            
            var result = ConvertToShapeStates(nativeResult);
            
            nativeResult.Dispose();
            composer.Dispose();
            return result;
        }

        public static List<TriangleColliderState> ConvertToShapeStates(NativeArray<Unity.U2D.Physics.PolygonGeometry> polygons)
        {
            var result = new List<TriangleColliderState>(polygons.Length * 3);
            
            foreach (var polygon in polygons)
            {
                switch (polygon.count)
                {
                    case 3:
                        AddTriangle(polygon.vertices, 1, 2, 0);
                        break;
                    case 4:
                        AddTriangle(polygon.vertices, 1, 2, 0);
                        AddTriangle(polygon.vertices, 2, 3, 0);
                        break;
                    case 5:
                        AddTriangle(polygon.vertices, 1, 2, 0);
                        AddTriangle(polygon.vertices, 2, 3, 0);
                        AddTriangle(polygon.vertices, 3, 4, 0);
                        break;
                    case 6:
                        AddTriangle(polygon.vertices, 1, 2, 0);
                        AddTriangle(polygon.vertices, 2, 3, 0);
                        AddTriangle(polygon.vertices, 3, 4, 0);
                        AddTriangle(polygon.vertices, 4, 5, 0);
                        break;
                    case 7:
                        AddTriangle(polygon.vertices, 1, 2, 0);
                        AddTriangle(polygon.vertices, 2, 3, 0);
                        AddTriangle(polygon.vertices, 3, 4, 0);
                        AddTriangle(polygon.vertices, 4, 5, 0);
                        AddTriangle(polygon.vertices, 5, 6, 0);
                        break;
                    case 8:
                        AddTriangle(polygon.vertices, 1, 2, 0);
                        AddTriangle(polygon.vertices, 2, 3, 0);
                        AddTriangle(polygon.vertices, 3, 4, 0);
                        AddTriangle(polygon.vertices, 4, 5, 0);
                        AddTriangle(polygon.vertices, 5, 6, 0);
                        AddTriangle(polygon.vertices, 6, 7, 0);
                        break;
                }
            }

            return result;
            
            void AddTriangle(Unity.U2D.Physics.PhysicsShape.ShapeArray vertices, int index1, int index2, int index3)
            {
                var point1 = vertices[index1];
                var point2 = vertices[index2];
                var point3 = vertices[index3];
                var triangle = new TriangleColliderState(point1, point2, point3);
                result.Add(triangle);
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