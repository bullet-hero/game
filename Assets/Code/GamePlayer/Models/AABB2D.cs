using System;
using System.Runtime.CompilerServices;
using Unity.Mathematics;

namespace BH.GamePlayer.Models
{
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public struct AABB2D : IEquatable<AABB2D>
    {
        /// <summary>
        /// The minimum point contained by the AABB. Invalid when any component exceeds <see cref="Max"/>.
        /// </summary>
        public float2 Min;

        /// <summary>
        /// The maximum point contained by the AABB. Invalid when any component is below <see cref="Min"/>.
        /// </summary>
        public float2 Max;

        /// <summary>
        /// Constructs the AABB with the given minimum and maximum. From a center and extents, use
        /// <see cref="CreateFromCenterAndExtents"/> or <see cref="CreateFromCenterAndHalfExtents"/>.
        /// </summary>
        /// <param name="min">Minimum point inside AABB.</param>
        /// <param name="max">Maximum point inside AABB.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public AABB2D(float2 min, float2 max)
        {
            Min = min;
            Max = max;
        }

        /// <summary>
        /// Creates the AABB from a center and FULL extents (the distance between <see cref="Min"/> and
        /// <see cref="Max"/>). For half extents use <see cref="CreateFromCenterAndHalfExtents"/>.
        /// </summary>
        /// <param name="center">Center of AABB.</param>
        /// <param name="extents">Full extents of AABB.</param>
        /// <returns>AABB created from inputs.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static AABB2D CreateFromCenterAndExtents(float2 center, float2 extents)
        {
            return CreateFromCenterAndHalfExtents(center, extents * 0.5f);
        }

        /// <summary>
        /// Creates the AABB from a center and HALF extents (half the distance between <see cref="Min"/> and
        /// <see cref="Max"/>). For full extents use <see cref="CreateFromCenterAndExtents"/>.
        /// </summary>
        /// <param name="center">Center of AABB.</param>
        /// <param name="halfExtents">Half extents of AABB.</param>
        /// <returns>AABB created from inputs.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static AABB2D CreateFromCenterAndHalfExtents(float2 center, float2 halfExtents)
        {
            return new AABB2D(center - halfExtents, center + halfExtents);
        }

        /// <summary> The componentwise distance between min and max. </summary>
        public float2 Extents => Max - Min;

        /// <summary> Half of <see cref="Extents"/>: Center -/+ HalfExtents gives Min/Max. </summary>
        public float2 HalfExtents => (Max - Min) * 0.5f;

        /// <summary>
        /// Computes the center of the AABB.
        /// </summary>
        public float2 Center => (Max + Min) * 0.5f;

        /// <summary>
        /// True if <see cref="Min"/> is componentwise less than or equal to <see cref="Max"/>.
        /// </summary>
        public bool IsValid => math.all(Min <= Max);
        
        /// <summary>
        /// Tests if the input point is contained by the AABB.
        /// </summary>
        /// <param name="point">Point to test.</param>
        /// <returns>True if AABB contains the input point.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Contains(float2 point) => math.all(point >= Min & point <= Max);

        /// <summary>
        /// Tests if the input AABB is contained entirely by this AABB.
        /// </summary>
        /// <param name="aabb">AABB to test.</param>
        /// <returns>True if input AABB is contained entirely by this AABB.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Contains(AABB2D aabb) => math.all((Min <= aabb.Min) & (Max >= aabb.Max));

        /// <summary>
        /// Tests if the input AABB overlaps this AABB.
        /// </summary>
        /// <param name="aabb">AABB to test.</param>
        /// <returns>True if input AABB overlaps with this AABB.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Overlaps(AABB2D aabb)
        {
            return math.all(Max >= aabb.Min & Min <= aabb.Max);
        }

        /// <summary>
        /// Expands the AABB by the given signed distance; a negative distance shrinks it.
        /// </summary>
        /// <param name="signedDistance">Signed distance to expand the AABB with.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Expand(float signedDistance)
        {
            Min -= signedDistance;
            Max += signedDistance;
        }

        /// <summary>
        /// Modifies this AABB so that it contains the given AABB; unchanged if it already does.
        /// </summary>
        /// <param name="aabb">AABB to encapsulate.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Encapsulate(AABB2D aabb)
        {
            Min = math.min(Min, aabb.Min);
            Max = math.max(Max, aabb.Max);
        }

        /// <summary>
        /// Modifies this AABB so that it contains the given point; unchanged if it already does.
        /// </summary>
        /// <param name="point">Point to encapsulate.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Encapsulate(float2 point)
        {
            Min = math.min(Min, point);
            Max = math.max(Max, point);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(AABB2D other)
        {
            return Min.Equals(other.Min) && Max.Equals(other.Max);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override string ToString()
        {
            return string.Format("AABB2D({0}, {1})", Min, Max);
        }
    }
}