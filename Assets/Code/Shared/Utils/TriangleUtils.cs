using System.Runtime.CompilerServices;
using Unity.Mathematics;

namespace BH.Shared.Utils
{
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public static class TriangleUtils
    {
        /// <summary>
        /// Finds the closest point on a 2D triangle to a given target point.
        /// </summary>
        public static float2 GetClosestPointOnTriangle(float2 p, float2 a, float2 b, float2 c)
        {
            // Compute vectors from vertex A to other vertices and to point
            float2 v0 = c - a, v1 = b - a, v2 = p - a;

            // Compute dot products needed for barycentric coordinates
            float dot00 = math.dot(v0, v0), dot01 = math.dot(v0, v1), dot02 = math.dot(v0, v2);
            float dot11 = math.dot(v1, v1), dot12 = math.dot(v1, v2);

            var invDenominator = 1f / (dot00 * dot11 - dot01 * dot01);
            var u = (dot11 * dot02 - dot01 * dot12) * invDenominator;
            var v = (dot00 * dot12 - dot01 * dot02) * invDenominator;

            // If point is inside the triangle, return the point itself
            if (u >= 0f && v >= 0f && u + v <= 1f) return p;

            // Closest point is on an edge or vertex - find the closest point on each edge
            
            // Edge AB
            var closestAb = GetClosestPointOnSegment(p, a, b);
            var distSqAb = math.distancesq(p, closestAb);

            // Edge BC
            var closestBc = GetClosestPointOnSegment(p, b, c);
            var distSqBc = math.distancesq(p, closestBc);

            // Edge CA
            var closestCa = GetClosestPointOnSegment(p, c, a);
            var distSqCa = math.distancesq(p, closestCa);

            // Return the closest one
            if (distSqAb <= distSqBc && distSqAb <= distSqCa)
                return closestAb;
            if (distSqBc <= distSqCa)
                return closestBc;
            return closestCa;
        }

        /// <summary>
        /// Finds the closest point on the line segment AB to point P.
        /// </summary>
        private static float2 GetClosestPointOnSegment(float2 p, float2 a, float2 b)
        {
            var ab = b - a;
            var lenSq = math.lengthsq(ab);

            // Degenerate segment: return either endpoint
            if (lenSq < 1e-10f) return a;

            var t = math.dot(p - a, ab) / lenSq;
            t = math.clamp(t, 0f, 1f);
            return a + t * ab;
        }
    }
}