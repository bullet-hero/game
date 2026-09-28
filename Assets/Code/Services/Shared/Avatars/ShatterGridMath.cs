using System.Runtime.CompilerServices;
using BH.Shared.Utils;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.Services.Shared.Avatars
{
    // THE BODY IS A GRID NOW, AND WHOLENESS IS WHAT IS LEFT OF IT. A fill amount over one shape is
    // what this wanted to be and is not drawable - no clipping, no stencil, baked geometry - so the
    // body is built out of cells instead and health takes them away. The hitbox ring underneath is
    // the skeleton the shell was hiding: at full wholeness nothing of it shows, and a body coming
    // apart is what reveals it.
    //
    // A LOST CELL IS A GHOST, NOT A HOLE (2026-09-28, after 1.0.0). When lost cells vanished, the
    // remaining health had to be read off an irregular shape with nothing to compare it against, and
    // playtesting said it read poorly. A lost cell now stays on the body, dark and half transparent
    // (GhostColor), so the whole square is always there and health reads as "lit out of 25" - the
    // amount-filled reading Just Shapes & Beats gets from a fill. The shatter itself was trimmed in
    // the same pass: less noise and shallower tears, so the lit/ghost boundary is one clean front.
    //
    // A RANK PER CELL, BUILT ONCE PER SEED. The first shape of this compared each cell's score
    // against wholeness directly and needed no state at all - and it does not work: three weighted
    // terms summed are a BELL, not a uniform spread, so nearly every score sat between 0.3 and 0.7.
    // Wholeness 0.25 took the whole body and 0.75 took nothing. Measured, not guessed: 0 cells left
    // at 0.25, 63 at 0.75.
    //
    // Ranking fixes the spread by construction - rank 0 is the first cell to go, rank 24 the last,
    // and wholeness w keeps the top w of them. The build is O(n log n) over 64 bytes and
    // runs when the SEED changes, i.e. once a level; AvatarData holds the result beside the skin
    // colours it already keeps.

    /// <summary>
    /// The avatar's body as a 5x5 grid: where each cell sits, and how lit wholeness still keeps it.
    /// </summary>
    public static class ShatterGridMath
    {
        /// <summary> Cells along one side of the body. </summary>
        public const int Side = 5;

        /// <summary> How many cells a whole body is made of. </summary>
        public const int CellCount = Side * Side;

        // A HAIR OVER 1/Side, because two cells sharing an exact edge show a seam under MSAA: the
        // edge lands mid-pixel and neither cell covers it fully. The overlap is a fiftieth of a cell
        // and is invisible; the seam was not.

        /// <summary> Size of one cell, in the body's own 1x1 space. </summary>
        public const float CellSize = 1.02f / Side;

        // HOW THE SHELL COMES APART, as three weights that sum to one:
        //
        //   distance - the rim goes first. A body eaten from the middle reads as a hole rather than
        //              as damage, and the rim is also where a hit visually lands.
        //   wound    - a few tears rather than an even fade. Without this the body dissolves like a
        //              fog, which says "fading out", not "taking damage".
        //   noise    - what keeps the two above from looking like a pattern, and what makes two
        //              avatars on one screen come apart differently.
        //
        // THE FIRST BALANCE WAS 0.45 / 0.3 / 0.25 AND READ WRONG: the tears cut too far in, so the
        // body lost its middle while the rim was still there, which is a hole rather than erosion.
        // 0.68 / 0.18 / 0.14 fixed that. With ghost cells the front between lit and dark IS the
        // health reading, so it was trimmed again to 0.8 / 0.12 / 0.08: the rim decides, the tears
        // only roughen the front.

        /// <summary> How much the rim is favoured over the middle. </summary>
        public const float DistanceWeight = 0.8f;

        /// <summary> How much a wound drags its neighbourhood out early. </summary>
        public const float WoundWeight = 0.12f;

        /// <summary> How much is left to the seed alone. </summary>
        public const float NoiseWeight = 1f - DistanceWeight - WoundWeight;

        /// <summary> How many tears a body carries. </summary>
        public const int WoundCount = 4;

        /// <summary> How wide a tear's pull reaches, in cells. </summary>
        public const float WoundRadius = 1.2f;

        /// <summary> Shortest a tear reaches in from the rim, as a fraction of the body. </summary>
        public const float WoundDepthMin = 0.18f;

        /// <summary> Longest it reaches. Well short of the middle on purpose. </summary>
        public const float WoundDepthMax = 0.38f;

        // WHAT A BODY AT NOTHING LOOKS LIKE WITH THE EFFECT OFF. Not zero: an invisible avatar is
        // not a readable one, and the skeleton ring underneath is the thing meant to show through,
        // not the whole screen. The same floor a skin's own minimum wholeness will take once skins
        // exist to carry one.

        /// <summary> Alpha the body fades to at zero wholeness when the shatter effect is off. </summary>
        public const float FadedAlpha = 0.25f;

        // DARK FIRST, TRANSPARENT SECOND, for the reason AvatarRingStyle's spent segment is dark:
        // alpha alone over a pale level reads as "still there". Not opaque, because the hitbox ring
        // under the body is what a lost cell is meant to reveal - a ghost that hid it would take the
        // hitbox reading away exactly as health runs out.

        /// <summary> How far a lost cell's colour is pulled towards <see cref="AvatarRingStyle.HitboxDim"/>. </summary>
        public const float GhostDarken = 0.6f;

        /// <summary> How opaque a lost cell stays, as a fraction of the body's own alpha. </summary>
        public const float GhostAlpha = 0.45f;

        /// <summary> The colour a fully lost cell is drawn in, for a body drawn in <paramref name="body"/>. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 GhostColor(float4 body)
            => new(math.lerp(body.xyz, AvatarRingStyle.HitboxDim.xyz, GhostDarken), body.w * GhostAlpha);

        /// <summary> A cell's colour at lit amount <paramref name="lit"/> (<see cref="CellAlpha"/>):
        /// the body's own at 1, its ghost at 0. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 GhostedCellColor(float4 body, float lit)
            => math.lerp(GhostColor(body), body, math.saturate(lit));

        // THREE CHANNELS OFF ONE SEED, because HashRandom's key is five authored coordinates plus a
        // channel and these three draws must never collide: a cell's noise, a tear's angle and that
        // tear's depth are different questions asked of the same seed. The band is this subsystem's
        // own, the way Core's RandomTracks carves one out per feature.

        private const int ChannelNoise = 0x0501;
        private const int ChannelWoundAngle = 0x0502;
        private const int ChannelWoundDepth = 0x0503;

        /// <summary> Where cell <paramref name="index"/> sits, in the body's own 1x1 space. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 CellPosition(int index)
        {
            var x = index % Side;
            var y = index / Side;

            // The grid is centred on the body, so the first cell's centre is half a cell in from the
            // rim rather than on it.
            return new float2(
                (x + 0.5f) / Side - 0.5f,
                (y + 0.5f) / Side - 0.5f);
        }

        // THE SCORE IS AN ORDERING, NOT A THRESHOLD - see the type's own header for what that
        // distinction cost. Only its relative value matters, so the weights can be tuned for how the
        // tear LOOKS without anyone having to think about how many cells a given wholeness keeps.

        /// <summary> How early cell <paramref name="index"/> gives way. Higher goes first. </summary>
        public static float CellScore(int index, uint seed)
        {
            var position = CellPosition(index);

            // DERIVED FROM Side RATHER THAN WRITTEN DOWN: a corner cell's centre sits half a cell in
            // from each rim, so the far corner is (0.5 - 0.5/Side) on both axes. A constant here was
            // right for the 8x8 this started as and silently wrong for every other size - the far
            // cells simply stopped reaching 1 and the rim bias weakened.
            var cornerDistance = (0.5f - 0.5f / Side) * math.SQRT2;
            var distance = math.saturate(math.length(position) / cornerDistance);

            var noise = HashRandom.ToFloat01(HashRandom.Hash(seed, index, 0, 0, 0, ChannelNoise));
            var wound = WoundInfluence(position, seed);

            return DistanceWeight * distance + WoundWeight * wound + NoiseWeight * noise;
        }

        // RANK 0 GOES FIRST. Built by scoring every cell and ordering them, which is an insertion
        // sort over 64 bytes - shorter than the comment explaining why a cleverer one is not needed.

        /// <summary> The order cells give way in: entry i is cell i's rank, 0 being the first to go. </summary>
        public static FixedList128Bytes<byte> BuildRanks(uint seed)
        {
            var scores = new FixedList512Bytes<float>();
            var order = new FixedList128Bytes<byte>();

            for (var i = 0; i < CellCount; i++)
            {
                scores.Add(CellScore(i, seed));
                order.Add((byte)i);
            }

            // Descending by score, so order[0] is the cell that goes first.
            for (var i = 1; i < CellCount; i++)
            {
                var cell = order[i];
                var score = scores[cell];
                var j = i - 1;
                while (j >= 0 && scores[order[j]] < score)
                {
                    order[j + 1] = order[j];
                    j--;
                }
                order[j + 1] = cell;
            }

            var ranks = new FixedList128Bytes<byte>();
            for (var i = 0; i < CellCount; i++) ranks.Add(0);
            for (var rank = 0; rank < CellCount; rank++) ranks[order[rank]] = (byte)rank;
            return ranks;
        }

        // A CELL FADES OUT RATHER THAN BLINKING OUT, and the width below is what makes that visible:
        // with a hard cutoff exactly one cell changes per 1/36 of wholeness, which at any real
        // animation speed is a row of squares popping. A quarter of the range means several cells
        // are part-way at once, so the shell has a soft edge that travels inwards.
        //
        // THE VANISH POINTS ARE SQUEEZED BY THE SAME WIDTH, which is the whole trick: spread evenly
        // over [0, 1] the outermost cell would still be fading at full wholeness. Multiplying by
        // (1 - FadeWidth) leaves exactly that much headroom, so wholeness 1 is every cell solid and
        // wholeness 0 is every cell gone - the two values that have to be exact.

        /// <summary> How much of the wholeness range one cell's fade is spread over. </summary>
        public const float FadeWidth = 0.26f;

        // THE LAST CELL IN THE TEAR ORDER HOLDS while anything is left, rather than fading on the
        // ramp with the rest: the soft front means no cell is ever fully lit at a wholeness as low as
        // one cell's worth, and "the last of it" has to read as one clear cell, not a smear of four
        // at a third each. It goes only at exactly zero, which nothing but a hard reset reaches.

        /// <summary> How lit a cell of this rank is at this wholeness, in [0, 1] - its alpha for a
        /// grid that loses cells (the shadow), its body-to-ghost blend for one that keeps them. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float CellAlpha(int rank, float wholeness)
        {
            if (rank >= CellCount - 1) return wholeness > 0f ? 1f : 0f;

            var vanish = (CellCount - 1 - rank) / (float)CellCount * (1f - FadeWidth);
            return math.saturate((math.saturate(wholeness) - vanish) / FadeWidth);
        }

        // A TEAR IS A SEGMENT FROM THE RIM INWARDS, not a blob: it starts on the body's edge at an
        // angle the seed picks and reaches towards - but not to - the middle, so the shell opens up
        // from outside rather than hollowing out. Distance to the segment is what spreads its pull,
        // so a cell beside a tear leaves before a cell the same distance out on clean shell.

        /// <summary> How strongly the nearest tear pulls at <paramref name="position"/>, in [0, 1]. </summary>
        public static float WoundInfluence(float2 position, uint seed)
        {
            var strongest = 0f;

            for (var i = 0; i < WoundCount; i++)
            {
                var angle = HashRandom.ToFloat01(HashRandom.Hash(seed, i, 0, 0, 0, ChannelWoundAngle))
                            * 2f * math.PI;
                var depth = math.lerp(WoundDepthMin, WoundDepthMax,
                    HashRandom.ToFloat01(HashRandom.Hash(seed, i, 0, 0, 0, ChannelWoundDepth)));

                var direction = new float2(math.sin(angle), math.cos(angle));
                var start = direction * 0.5f;
                var end = start - direction * depth;

                var distance = DistanceToSegment(position, start, end) * Side;
                var influence = 1f - math.saturate(distance / WoundRadius);
                strongest = math.max(strongest, influence);
            }

            return strongest;
        }

        /// <summary> Shortest distance from <paramref name="point"/> to the segment a-b. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float DistanceToSegment(float2 point, float2 a, float2 b)
        {
            var ab = b - a;
            var lengthSq = math.lengthsq(ab);
            if (lengthSq <= math.EPSILON) return math.length(point - a);

            var t = math.saturate(math.dot(point - a, ab) / lengthSq);
            return math.length(point - (a + ab * t));
        }
    }
}
