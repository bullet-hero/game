using System;
using UnityEngine;

namespace BH.Services.Shared.Arena
{
    // ONE SET OF NUMBERS FOR EVERY ARENA. The menu's background and the sandbox play the same attacks,
    // and a preset tuned in one place and re-typed in another is how the two would drift apart. The
    // field names are the ones BackgroundBotService.Settings carried, which is what lets
    // MenuScope.prefab keep its serialized values across the move - Unity matches a serialized class
    // by field name, not by type.

    /// <summary> The numbers an arena is built from - its pool, pacing and every attack preset. </summary>
    [Serializable]
    public class ArenaSettings
    {
        // The ceiling the whole arena is sized from, and the one number that has to be a hard cap
        // rather than a tendency: the menu's bot is REACTIVE (its hazards are inframe, so it can
        // see no future - see ReflexProfile.MenuArena), and a reactive dodger cannot thread a gap
        // that needs timing. A moment where every route is covered is not a hard moment, it is an
        // unfair one.
        public int maxHazards = 128;

        /// <summary> Hazards that may be in the air at once. Bounded by the pool, not by it. </summary>
        public int maxConcurrentHazards = 24;

        // Waves overlap by life/gap, so this is what decides how many patterns are on screen at
        // once rather than any cap: at 1.3s against lives of two to five seconds, three or four
        // are in the air together. maxConcurrentHazards is only the ceiling that stops a run of
        // wide waves from filling the arena.

        /// <summary> Seconds between one wave and the next. </summary>
        public float waveGapSeconds = 1.3f;

        /// <summary> Side of an ordinary hazard, in world units. </summary>
        public float hazardSize = 1f;

        /// <summary> Smallest gap left between two hazards of one wave, in world units. A wave is
        /// thinned until it fits, so on a 17.8-wide arena this is about five lanes. </summary>
        public float minGap = 2.5f;

        // SPEEDS ARE ABSOLUTE, IN WORLD UNITS PER SECOND, and they differ per preset because the
        // ESCAPE differs. The arena is 17.8 x 10 and the avatar walks at 15 a second:
        //
        //   - a volley and rain are left SIDEWAYS, so they may cross faster than the avatar walks
        //     and still be trivially fair - stepping out of a line costs one avatar width;
        //   - an aimed shot is a race against the shot itself, and it is the one preset that
        //     chases, so it stays well under walking pace;
        //   - both rings are races against a rim, so they are the slowest things in the arena.
        //
        // One shared duration could express none of this, which is how the aimed shot previously
        // ended up travelling as fast as the volley.

        /// <summary> Fastest thing here, and deliberately above walking pace. </summary>
        public float volleySpeed = 13f;

        public float rainSpeed = 8f;

        /// <summary> Spread of rain speeds either side of <see cref="rainSpeed"/>, as a fraction.
        /// This is the stagger: a slower drop simply arrives later. </summary>
        public float rainSpeedJitter = 0.3f;

        /// <summary> The only preset that aims, so the slowest of the travelling ones. </summary>
        public float aimedSpeed = 5f;

        public int volleyCount = 6;
        public int rainCount = 7;
        public int aimedCount = 3;

        /// <summary> A bloom's final diameter, as a fraction of the arena's shorter half-extent. </summary>
        public float bloomRadiusFraction = 0.55f;

        /// <summary> How far from the avatar a bloom must be centred, in world units. Kept under
        /// the arena's own half-height (5), or the placement search fails every time and the
        /// preset silently never fires. </summary>
        public float bloomClearance = 4f;

        /// <summary> How fast a bloom's rim travels outward. A race against a rim, so it is one of
        /// the slow ones. </summary>
        public float bloomRimSpeed = 3.5f;

        // The one attack with no walking answer - see ClosingRingAttack. Deliberately the slowest
        // rim in the arena: the trap is that the ring outgrows the ARENA, not that it outruns the
        // avatar, and a faster rim would only take away the seconds a bot that decides late needs
        // to see it coming.

        /// <summary> How fast the closing ring's rim travels outward. </summary>
        public float closingRingRimSpeed = 3f;

        /// <summary> How far past the arena's far corner the ring grows. Above 1 by definition -
        /// it has to leave no outside to stand in. </summary>
        public float closingRingOvershoot = 1.25f;

        /// <summary> How long a hazard takes to fade in, and to fade out again before it dies.
        /// Cosmetic only - the hitbox is live for the whole lifetime, fades included. </summary>
        public float fadeSeconds = 0.1f;

        public float sweepThicknessScale = 0.7f;

        /// <summary> A sweep's length as a multiple of the arena's half-diagonal. Above 2 it
        /// reaches past the far edge from wherever it is hinged, which is what makes it a bar
        /// across the whole screen rather than a spoke in one corner. </summary>
        public float sweepLengthScale = 3.6f;

        /// <summary> Full turns a sweep makes over its life. One means it comes all the way back
        /// round. </summary>
        public float sweepTurnsPerLife = 1f;

        /// <summary> How long a sweep stays up. With turnsPerLife this is its angular speed. </summary>
        public float sweepLifeSeconds = 5f;

        public Color hazardColor = new(1f, 0.35f, 0.45f, 0.85f);
    }
}
