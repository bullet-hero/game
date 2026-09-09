using System;
using System.Runtime.CompilerServices;
using BH.Core.Models.States;
using BH.GamePlayer.Models;
using BH.Shared;
using BH.SDK.Transforms;
using BH.Shared.Utils;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.GamePlayer.Utils
{
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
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

        // A collider vertex goes through the SAME mapping the renderer applies to the same shape's
        // mesh (RectTransform2D.GetRootMatrix), and that is a contract rather than a coincidence: a
        // hitbox that does not sit where its shape is drawn is invisible by construction. It used
        // not to hold - the narrowphase scaled by `scale` alone and treated `position` (the PIVOT
        // point) as the shape's centre, while the rendered mesh AND this file's own GetAABB
        // broadphase both went through `size` and `pivot`. Every object with a non-default Size or
        // Pivot therefore carried a hitbox matching neither its art nor its own AABB pre-check.
        //
        // Derived from GetRootMatrix directly: for a local vertex v,
        //   P = R(rotation) * ((v - (pivot - 0.5)) * size * scale) + position
        // The two must stay in lockstep - ColliderMappingTests is what fails if they drift again.

        /// <summary> Maps a shape's authored triangle into world space, exactly as the renderer
        /// maps that same shape's mesh. </summary>
        public static TriangleShapeState LocalToGlobal(this RectTransform2D transform,
            TriangleShapeState triangle)
        {
            math.sincos(transform.rotation, out var sin, out var cos);
            return transform.LocalToGlobalFast(triangle, sin, cos);
        }

        /// <summary> LocalToGlobal with the caller's own precomputed sin/cos - what the collision
        /// jobs use, since every triangle of one object shares that object's rotation. </summary>
        public static TriangleShapeState LocalToGlobalFast(this RectTransform2D transform,
            TriangleShapeState triangle, float sin, float cos)
        {
            var fullSize = transform.FullSize;
            var pivotOffset = transform.pivot - 0.5f;
            return new TriangleShapeState
            {
                point1 = ((triangle.point1 - pivotOffset) * fullSize).RotateVectorFast(sin, cos) + transform.position,
                point2 = ((triangle.point2 - pivotOffset) * fullSize).RotateVectorFast(sin, cos) + transform.position,
                point3 = ((triangle.point3 - pivotOffset) * fullSize).RotateVectorFast(sin, cos) + transform.position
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