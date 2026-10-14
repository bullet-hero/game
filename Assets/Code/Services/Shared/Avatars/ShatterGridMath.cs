using System.Runtime.CompilerServices;
using BH.Shared.Utils;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.Services.Shared.Avatars
{
    // The body is a grid; wholeness is what is left of it (no clipping, so no fill amount). A lost cell is a
    // GHOST, not a hole. A RANK per cell is built once per seed: summed weights are a bell, not a spread.
    // Docs/Issues/AVATAR_HUD_HISTORY.md

    /// <summary>
    /// The avatar's body as a 5x5 grid: where each cell sits, and how lit wholeness still keeps it.
    /// </summary>
    public static class ShatterGridMath
    {
        /// <summary> Cells along one side of the body. </summary>
        public const int Side = 5;

        /// <summary> How many cells a whole body is made of. </summary>
        public const int CellCount = Side * Side;

        // A HAIR OVER 1/Side for an OPAQUE cell only: an exact shared edge shows a seam under MSAA.
        // A translucent cell takes the exact size - its overlap is a strip blended twice, a visible grid.

        /// <summary> Size of an opaque cell, in the body's own 1x1 space. </summary>
        public const float CellSize = 1.02f / Side;

        /// <summary> Size of a translucent cell: exact, so no strip is blended twice. </summary>
        public const float ExactCellSize = 1f / Side;

        /// <summary> The size a cell drawn at <paramref name="alpha"/> takes. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float CellSizeFor(float alpha) => alpha >= 1f ? CellSize : ExactCellSize;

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

            // Derived from Side, not a constant: a constant was right for the 8x8 this started as only.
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

        // A cell FADES out (a hard cutoff pops a row of squares); the vanish points are squeezed by this
        // width so wholeness 1 is every cell solid and 0 every cell gone.

        /// <summary> How much of the wholeness range one cell's fade is spread over. </summary>
        public const float FadeWidth = 0.26f;

        // The last cell in the tear order holds fully lit while anything is left; it goes at exactly zero.

        /// <summary> How lit a cell of this rank is at this wholeness, in [0, 1] - its alpha for a
        /// grid that loses cells (the shadow), its body-to-ghost blend for one that keeps them. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float CellAlpha(int rank, float wholeness)
        {
            if (rank >= CellCount - 1) return wholeness > 0f ? 1f : 0f;

            var vanish = (CellCount - 1 - rank) / (float)CellCount * (1f - FadeWidth);
            return math.saturate((math.saturate(wholeness) - vanish) / FadeWidth);
        }

        // A tear is a segment from the rim inwards, reaching towards but not to the middle.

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