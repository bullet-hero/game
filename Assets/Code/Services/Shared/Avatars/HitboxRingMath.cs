using System.Runtime.CompilerServices;
using BH.SDK.Rules;
using Unity.Mathematics;

namespace BH.Services.Shared.Avatars
{
    // THE RING IS THE HITBOX AND THE HEALTH AT ONCE, and the order of those two words is the design:
    // it is drawn at exactly AvatarRules.CollisionScale whatever the health is, because the drawn
    // body is 1x1 against a collision radius of 0.4 and nothing on screen says so today. Health is
    // then WHICH segments are lit rather than HOW MANY exist.
    //
    // A ring whose segments are REMOVED as lives are spent was the obvious shape and is the wrong
    // one: it leaves a single dot at 1 HP, i.e. it destroys the hitbox reading exactly at the moment
    // a player needs it most. Dimming keeps the circle a circle for the whole run.
    //
    // EVERYTHING HERE IS IN THE AVATAR'S OWN LOCAL SPACE, where the body is 1x1 and the collision
    // radius is CollisionScale flat - AvatarData.SetRun scales the ROOT by avatarScale, so a child
    // that multiplied by it again would grow quadratically with the level's player-size track.

    /// <summary>
    /// The dashed hitbox ring: how many segments it has, which of them are lit, and where each sits.
    /// </summary>
    public static class HitboxRingMath
    {
        /// <summary> Hard ceiling on the segment pool, which <see cref="AvatarData"/> allocates once. </summary>
        public const int MaxSegments = 40;

        // A DASHED CIRCLE, NOT A BEAD NECKLACE, and the count is what decides which of the two it
        // reads as: at ten dots the gaps are longer than the dots and the eye joins nothing up. The
        // dot size falls out of the count (DutyCycle x rim / N), so doubling the count halves the
        // dot for free - that is one number, not two.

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

        // ONE LIFE IS ALWAYS A WHOLE NUMBER OF SEGMENTS, which is the entire reason for the multiple:
        // a ring of a fixed size would have to light 4.8 segments for one life out of five, and there
        // is no half-lit dot. So the count is a MULTIPLE of lifeCount, raised until it reads as a
        // ring. At 16 lives that is 32 segments, at 5 it is 20, at 3 it is 21 - every result lands
        // in [MinSegments, MaxSegments] for every lifeCount the launch screen can produce (1..16).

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
