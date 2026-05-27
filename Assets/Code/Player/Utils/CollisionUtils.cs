using System;
using BH.Core.Models.Values;
using BH.Core.Utils;
using BH.Player.Models;
using BH.Shared.Utils;
using Unity.Mathematics;

namespace BH.Player.Utils
{
    public static class CollisionUtils
    {
        public static AABB2D GetAABB(float2 center, float radius)
        {
            var min = new float2(center.x - radius, center.y - radius);
            var max = new float2(center.x + radius, center.y + radius);
            return new AABB2D(min, max);
        }
        
        public static AABB2D GetAABB(this InstanceTransform transform)
        {
            Span<float2> corners = stackalloc float2[]
            {
                new float2(-0.5f, -0.5f),
                new float2( 0.5f, -0.5f),
                new float2( 0.5f,  0.5f),
                new float2(-0.5f,  0.5f),
            };
            
            var cos = math.cos(transform.Rot);
            var sin = math.sin(transform.Rot);
            
            var worldMin = new float2(float.PositiveInfinity);
            var worldMax = new float2(float.NegativeInfinity);

            for (var i = 0; i < 4; i++)
            {
                var scaled = corners[i] * transform.Sca;
                var rotated = scaled.RotateVectorFast(sin, cos);
                var worldPoint = rotated + transform.Pos;

                worldMin = math.min(worldMin, worldPoint);
                worldMax = math.max(worldMax, worldPoint);
            }

            return new AABB2D { Min = worldMin, Max = worldMax };
        }

        public static void GlobalToLocal(this InstanceTransform transform,
            in float2 globalCenter, in float globalRadius,
            out float2 localCenter, out float localRadius)
        {
            var translated = globalCenter - transform.Pos;
            
            float sin = math.sin(-transform.Rot), cos = math.cos(-transform.Rot);
            var rotatedX = translated.x * cos - translated.y * sin;
            var rotatedY = translated.x * sin + translated.y * cos;
            localCenter = new float2(rotatedX / transform.Sca.x, rotatedY / transform.Sca.y);
            
            // Can be inaccurate
            // var uniformScale = (transform.Sca.x + transform.Sca.y) * 0.5f;
            var uniformScale = math.max(transform.Sca.x, transform.Sca.y);
            localRadius = globalRadius / uniformScale;
        }

        public static TriangleColliderState LocalToGlobal(this InstanceTransform transform,
            TriangleColliderState triangle)
        {
            float sin = math.sin(transform.Rot), cos = math.cos(transform.Rot);
            return new TriangleColliderState
            {
                Point1 = (triangle.Point1 * transform.Sca).RotateVectorFast(sin, cos) + transform.Pos,
                Point2 = (triangle.Point2 * transform.Sca).RotateVectorFast(sin, cos) + transform.Pos,
                Point3 = (triangle.Point3 * transform.Sca).RotateVectorFast(sin, cos) + transform.Pos
            };
        }
        public static TriangleColliderState LocalToGlobalFast(this InstanceTransform transform,
            TriangleColliderState triangle, float sin, float cos)
        {
            return new TriangleColliderState
            {
                Point1 = (triangle.Point1 * transform.Sca).RotateVectorFast(sin, cos) + transform.Pos,
                Point2 = (triangle.Point2 * transform.Sca).RotateVectorFast(sin, cos) + transform.Pos,
                Point3 = (triangle.Point3 * transform.Sca).RotateVectorFast(sin, cos) + transform.Pos
            };
        }
    }
}