using Unity.Mathematics;

namespace BH.Services.Shared.Arena
{
    // Speed is NOT shared: each preset owns its own (world units/s), because it depends on the direction of
    // the escape (sideways may outpace the walk, a race may not). Docs/Issues/MENU_BACKGROUND_HISTORY.md

    /// <summary> Shared tunables handed to every <see cref="IArenaAttack"/>. </summary>
    public readonly struct ArenaAttackTuning
    {
        /// <summary> Side of an ordinary hazard, in world units. </summary>
        public readonly float HazardSize;

        /// <summary> Smallest gap left between two hazards of one wave, in world units. A wave is
        /// thinned until it fits rather than being packed tighter - a wall with no passable gap is
        /// not a hard moment for a reactive dodger, it is an unfair one. </summary>
        public readonly float MinGap;

        /// <summary> What a hazard is drawn in. </summary>
        public readonly float4 Color;

        public ArenaAttackTuning(float hazardSize, float minGap, float4 color)
        {
            HazardSize = math.max(hazardSize, 0.01f);
            MinGap = math.max(minGap, 0.01f);
            Color = color;
        }

        /// <summary> How many hazards fit across <paramref name="span"/> world units while keeping
        /// <see cref="MinGap"/> between their centres. Always at least one. </summary>
        public int FitAcross(float span, int wanted)
        {
            var fits = (int)(span / (HazardSize + MinGap));
            return math.max(1, math.min(wanted, fits));
        }
    }
}