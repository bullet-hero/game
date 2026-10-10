using System.Runtime.CompilerServices;
using BH.SDK.Rules;
using Unity.Mathematics;

namespace BH.Services.Shared.Avatars
{
    // The ring is the hitbox AND the health: always at CollisionScale, health is WHICH segments are lit.
    // Everything is in the avatar's LOCAL space (the root is scaled by avatarScale; scaling again is
    // quadratic).

    /// <summary>
    /// The dashed hitbox ring: how many segments it has, which of them are lit, and where each sits.
    /// </summary>
    public static class HitboxRingMath
    {
        /// <summary> Hard ceiling on the segment pool, which <see cref="AvatarData"/> allocates once. </summary>
        public const int MaxSegments = 40;

        // A dashed circle, not a bead necklace: the count decides which; the dot size falls out of it.

        /// <summary> Fewest segments that still read as a dashed circle. </summary>
        public const int MinSegments = 20;

        /// <summary> What an immortal run draws: a ring with nothing to count. </summary>
        public const int ImmortalSegments = 24;

        // HOW MUCH OF THE RIM IS INK. A duty of 1 would be a solid ring and 0 an invisible one; the
        // value is what makes the gap read as a gap at ten segments without the dots touching at
        // twenty. It is not a setting - the opacity slider is the only knob this ring exposes.

        /// <summary> Fraction of the rim each segment covers. </summary>
        public const float DutyCycle = 0.5f;

        /// <summary> Radius of the ring, in the avatar's local space - the collision radius itself. </summary>
        public const float Radius = AvatarRules.CollisionScale;

        // The count is a MULTIPLE of lifeCount so one life is a whole number of dots; in [Min, Max] for 1..16
        // lives.

        /// <summary> How many segments a run with <paramref name="lifeCount"/> lives draws. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int SegmentCount(int lifeCount)
        {
            if (lifeCount <= 0) return ImmortalSegments;

            var perLife = (MinSegments + lifeCount - 1) / lifeCount;
            return math.min(lifeCount * perLife, MaxSegments);
        }

        /// <summary> How many of those segments are lit with <paramref name="lifeLeft"/> lives still in hand. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int LitCount(int lifeCount, int lifeLeft, int segmentCount)
        {
            if (lifeCount <= 0) return segmentCount;

            var alive = math.clamp(lifeLeft, 0, lifeCount);
            return alive * segmentCount / lifeCount;
        }

        // CLOCKWISE FROM STRAIGHT UP, which is the convention the shape catalogue itself is built in
        // (ShapeLoopUtils measures a rim's angles the same way). Segment 0 therefore sits at the top
        // of the avatar and the ring drains in reading order.

        /// <summary> Where segment <paramref name="index"/> of <paramref name="segmentCount"/> sits. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 SegmentPosition(int index, int segmentCount)
        {
            if (segmentCount <= 0) return float2.zero;

            var angle = 2f * math.PI * index / segmentCount;
            return new float2(math.sin(angle), math.cos(angle)) * Radius;
        }

        /// <summary> Diameter of one segment, so the gaps stay gaps at every count. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float SegmentSize(int segmentCount)
        {
            if (segmentCount <= 0) return 0f;

            return DutyCycle * 2f * math.PI * Radius / segmentCount;
        }
    }
}
