using System;
using System.Runtime.CompilerServices;
using BH.Core.Models.States;
using BH.GamePlayer.Models;
using BH.Shared;
using BH.Shared.Transforms;
using BH.Shared.Utils;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.GamePlayer.Utils
{
    public static class CollisionUtils
    {
        public static AABB2D GetAABB(float2 center, float radius)
        {
            var min = new float2(center.x - radius, center.y - radius);
            var max = new float2(center.x + radius, center.y + radius);
            return new AABB2D(min, max);
        }
        
        public static AABB2D GetAABB(this RectTransform2D transform)
        {
            var corners = new NativeArray<float2>(4, Allocator.Temp);
            transform.GetCorners(corners);
            
            math.sincos(transform.rotation, out var sin, out var cos);
            
            var worldMin = new float2(float.PositiveInfinity);
            var worldMax = new float2(float.NegativeInfinity);

            for (var i = 0; i < 4; i++)
            {
                var scaled = corners[i] * transform.scale;
                var rotated = scaled.RotateVectorFast(sin, cos);
                var worldPoint = rotated + transform.position;

                worldMin = math.min(worldMin, worldPoint);
                worldMax = math.max(worldMax, worldPoint);
            }

            corners.Dispose();
            return new AABB2D { Min = worldMin, Max = worldMax };
        }

        public static void GlobalToLocal(this RectTransform2D transform,
            in float2 globalCenter, in float globalRadius,
            out float2 localCenter, out float localRadius)
        {
            var translated = globalCenter - transform.position;
            
            math.sincos(-transform.rotation, out var sinInv, out var cosInv);
            var rotated = translated.RotateVectorFast(sinInv, cosInv);
            localCenter = rotated / transform.scale;
            
            // Can be inaccurate for collision, try local to global
            var absScale = math.abs(transform.scale);
            var minAbsScale = math.min(absScale.x, absScale.y);
            localRadius = globalRadius / minAbsScale;
        }

        public static TriangleColliderState LocalToGlobal(this RectTransform2D transform,
            TriangleColliderState triangle)
        {
            math.sincos(transform.rotation, out var sin, out var cos);
            return new TriangleColliderState
            {
                point1 = (triangle.point1 * transform.scale).RotateVectorFast(sin, cos) + transform.position,
                point2 = (triangle.point2 * transform.scale).RotateVectorFast(sin, cos) + transform.position,
                point3 = (triangle.point3 * transform.scale).RotateVectorFast(sin, cos) + transform.position
            };
        }
        public static TriangleColliderState LocalToGlobalFast(this RectTransform2D transform,
            TriangleColliderState triangle, float sin, float cos)
        {
            return new TriangleColliderState
            {
                point1 = (triangle.point1 * transform.scale).RotateVectorFast(sin, cos) + transform.position,
                point2 = (triangle.point2 * transform.scale).RotateVectorFast(sin, cos) + transform.position,
                point3 = (triangle.point3 * transform.scale).RotateVectorFast(sin, cos) + transform.position
            };
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 ClampCircleInRect(float2 position, float radius, RectTransform2D rect)
        {
            var center = rect.GetCenterPoint();
            var offset = position - center;

            math.sincos(-rect.rotation, out var sinInv, out var cosInv);
            var localOffset = offset.RotateVectorFast(sinInv, cosInv) / rect.scale;

            var absScale = math.abs(rect.scale);
            var minAbsScale = math.min(absScale.x, absScale.y);
            var localRadius = radius / minAbsScale;

            var bound = math.max(rect.HalfSize - localRadius, float2.zero);
            var clampedLocal = math.clamp(localOffset, -bound, bound);

            math.sincos(rect.rotation, out var sin, out var cos);
            var clampedOffset = (clampedLocal * rect.scale).RotateVectorFast(sin, cos);

            return center + clampedOffset;
        }
    }
}