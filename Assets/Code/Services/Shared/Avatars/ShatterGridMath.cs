using System.Runtime.CompilerServices;
using BH.Shared.Utils;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.Services.Shared.Avatars
{
    // The body is a grid; wholeness is what is left of its FILLED cells (no clipping, so no fill amount). A
    // lost cell is a GHOST, not a hole; an empty cell is a hole. A RANK per filled cell is built once per
    // seed: summed weights are a bell, not a spread. Docs/Issues/AVATAR_HUD_HISTORY.md

    /// <summary>
    /// The avatar's body as a grid of a skin's size, some cells empty: where each cell sits, and how lit
    /// wholeness still keeps it. Index 0 is bottom-left, rows run upwards.
    /// </summary>
    public static class ShatterGridMath
    {
        // A HAIR OVER 1/n for an OPAQUE cell only: an exact shared edge shows a seam under MSAA.
        // A translucent cell takes the exact size - its overlap is a strip blended twice, a visible grid.

        /// <summary> How much an opaque cell overlaps its neighbours, as a factor of its exact size. </summary>
        public const float OpaqueOverlap = 1.02f;

        /// <summary> Size of an opaque cell, in the body's own 1x1 space. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 CellSize(int columns, int rows) => OpaqueOverlap * ExactCellSize(columns, rows);

        // Cells are square: the longer side of the grid spans the body, so a 5x8 grid is a tall body,
        // not a square one with stretched cells.

        /// <summary> Size of a translucent cell: exact, so no strip is blended twice. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 ExactCellSize(int columns, int rows) => new(1f / math.max(columns, rows));

        /// <summary> The size a cell drawn at <paramref name="alpha"/> takes. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 CellSizeFor(float alpha, int columns, int rows)
            => alpha >= 1f ? CellSize(columns, rows) : ExactCellSize(columns, rows);

        // Three weights summing to one: the rim goes first (distance), a few tears (wound), noise. The rim
        // decides because the lit/ghost front IS the health reading. AVATAR_HUD_HISTORY.md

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

        // Not zero: an invisible avatar is not a readable one; the ring underneath is what should show
        // through.

        /// <summary> Alpha the body fades to at zero wholeness when the shatter effect is off. </summary>
        public const float FadedAlpha = 0.25f;

        // Dark first, transparent second (as the spent ring segment), and not opaque: it must not hide the
        // ring.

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

        // Three channels off one seed, in this subsystem's own band of HashRandom channels.

        private const int ChannelNoise = 0x0501;
        private const int ChannelWoundAngle = 0x0502;
        private const int ChannelWoundDepth = 0x0503;

        /// <summary> Where cell <paramref name="index"/> sits, in the body's own 1x1 space. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 CellPosition(int index, int columns, int rows)
        {
            var x = index % columns;
            var y = index / columns;

            // The grid is centred on the body, so the first cell's centre is half a cell in from the
            // grid's edge rather than on it.
            var side = (float)math.max(columns, rows);
            return new float2(
                (x + 0.5f - columns * 0.5f) / side,
                (y + 0.5f - rows * 0.5f) / side);
        }

        // THE SCORE IS AN ORDERING, NOT A THRESHOLD - see the type's own header for what that
        // distinction cost. Only its relative value matters, so the weights can be tuned for how the
        // tear LOOKS without anyone having to think about how many cells a given wholeness keeps.

        /// <summary> How early cell <paramref name="index"/> gives way. Higher goes first. </summary>
        public static float CellScore(int index, uint seed, int columns, int rows)
        {
            var position = CellPosition(index, columns, rows);

            // The corner CELL's centre, derived from the grid: a constant is right for one grid only.
            var cornerDistance = math.length(new float2(columns - 1, rows - 1) * 0.5f / math.max(columns, rows));
            cornerDistance = math.max(cornerDistance, 1e-4f);
            var distance = math.saturate(math.length(position) / cornerDistance);

            var noise = HashRandom.ToFloat01(HashRandom.Hash(seed, index, 0, 0, 0, ChannelNoise));
            var wound = WoundInfluence(position, seed, columns, rows);

            return DistanceWeight * distance + WoundWeight * wound + NoiseWeight * noise;
        }

        /// <summary> The rank an empty cell gets: it never gives way, because it is never there. </summary>
        public const byte EmptyRank = byte.MaxValue;

        // RANK 0 GOES FIRST. Only filled cells are ranked, 0..filled-1, by an insertion sort over at most
        // 64 entries - shorter than the comment explaining why a cleverer one is not needed.

        /// <summary> The order cells give way in: entry i is cell i's rank, 0 being the first to go, or
        /// <see cref="EmptyRank"/> where <paramref name="cellParts"/> holds 0. </summary>
        public static FixedList128Bytes<byte> BuildRanks(uint seed, int columns, int rows,
            in FixedList128Bytes<byte> cellParts)
        {
            var cellCount = columns * rows;
            var scores = new FixedList512Bytes<float>();
            var order = new FixedList128Bytes<byte>();

            for (var i = 0; i < cellCount; i++)
            {
                scores.Add(CellScore(i, seed, columns, rows));
                if (i < cellParts.Length && cellParts[i] != 0) order.Add((byte)i);
            }

            // Descending by score, so order[0] is the cell that goes first.
            for (var i = 1; i < order.Length; i++)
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
            for (var i = 0; i < cellCount; i++) ranks.Add(EmptyRank);
            for (var rank = 0; rank < order.Length; rank++) ranks[order[rank]] = (byte)rank;
            return ranks;
        }

        /// <summary> The lowest wholeness a body of <paramref name="filledCount"/> cells is floored at:
        /// one cell's worth, so the last cell still holds. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float MinWholeness(int filledCount) => 1f / math.max(1, filledCount);

        // A cell FADES out (a hard cutoff pops a row of squares); the vanish points are squeezed by this
        // width so wholeness 1 is every cell solid and 0 every cell gone.

        /// <summary> How much of the wholeness range one cell's fade is spread over. </summary>
        public const float FadeWidth = 0.26f;

        // The last cell in the tear order holds fully lit while anything is left; it goes at exactly zero.

        /// <summary> How lit a cell of this rank is at this wholeness, in [0, 1] - its alpha for a
        /// grid that loses cells (the shadow), its body-to-ghost blend for one that keeps them. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float CellAlpha(int rank, float wholeness, int filledCount)
        {
            if (rank >= filledCount - 1) return wholeness > 0f ? 1f : 0f;

            var vanish = (filledCount - 1 - rank) / (float)filledCount * (1f - FadeWidth);
            return math.saturate((math.saturate(wholeness) - vanish) / FadeWidth);
        }

        // A tear is a segment from the rim inwards, reaching towards but not to the middle.

        /// <summary> How strongly the nearest tear pulls at <paramref name="position"/>, in [0, 1]. </summary>
        public static float WoundInfluence(float2 position, uint seed, int columns, int rows)
        {
            var cellsAcross = (columns + rows) * 0.5f;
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

                var distance = DistanceToSegment(position, start, end) * cellsAcross;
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