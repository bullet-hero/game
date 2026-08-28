using Unity.Mathematics;

namespace BH.GamePlayer.Bots.Warm.Models
{
    // The bake's tunables flattened into one blittable value, exactly as ReflexRuntimeSettings is and
    // for the same reason: a job cannot hold a ScriptableObject.
    //
    // THE STRIDE IS NOT IN HERE. It is not authored - it is RESOLVED against the level's own length
    // and the memory cap, so it lives on WarmBakePlan beside the numbers it was derived from. Putting
    // it here would make it look like something an author picks, and hide the fact that a long level
    // silently gets a coarser plan than a short one.

    /// <summary>
    /// The warm bot's tunables in the form its bake consumes - see <see cref="WarmBotSettings"/> for
    /// what each one means and where it is authored.
    /// </summary>
    public readonly struct WarmRuntimeSettings
    {
        /// <summary> Grid size of one planning slot, in cells. </summary>
        public readonly int2 Resolution;

        /// <summary> Frames between two planning slots, before the memory cap has its say. </summary>
        public readonly int PreferredStride;

        /// <summary> Frames sampled into one slot's grid. Above 1 the grid is the pointwise MINIMUM
        /// clearance across the slot rather than a snapshot of its first frame - which is what makes
        /// a plan able to see content that moves inside a slot. </summary>
        public readonly int SweepSubSamples;

        /// <summary> Whether the forward trace may spend the dash as well as the repair pass. </summary>
        public readonly bool PlanWithDash;

        /// <summary> How many relaxation passes smooth the traced route. </summary>
        public readonly int SmoothPasses;

        /// <summary> How far one pass pulls a point towards its neighbours' midpoint. </summary>
        public readonly float SmoothWeight;

        /// <summary> How far one pass pushes a point up the interpolated clearance field, in cells. </summary>
        public readonly float RelaxStep;

        /// <summary> What moving costs, as a fraction of one slot's reach - the tie-break that stops
        /// a flat region being decided by scan order. </summary>
        public readonly float StepBias;

        /// <summary> Clearance saturates here, exactly as it does for the reflex bot: past this
        /// distance a collider is not a consideration, and it is what bounds how many cells one shape
        /// has to touch. </summary>
        public readonly float InfluenceRadius;

        /// <summary> Whether the rasterizer solves against real triangles rather than the shape's OBB.
        /// About four times the cost; the OBB is a proven lower bound and errs towards caution. </summary>
        public readonly bool UseTriangleDistance;

        /// <summary> How much the camera's own edge counts as an obstacle, in [0, 1]. </summary>
        public readonly float EdgeWeight;

        /// <summary> How far the avatar is inflated beyond its own radius when a cell centre is read,
        /// in avatar radii, capped at half a cell diagonal. The grid samples CENTRES, so without this
        /// a cell can be called clear on the strength of a point the avatar does not fit at. </summary>
        public readonly float SamplingMarginRadii;

        /// <summary> Clearance that counts as comfortable, in avatar radii. Above it a cell is not a
        /// better place to stand, only a different one - the same ceiling the reflex bot needs to stop
        /// migrating across the level forever. </summary>
        public readonly float ComfortRadii;

        /// <summary> What entering one lethal cell costs the plan, against a clearance deficit which
        /// is at most InfluenceRadius. It has to dominate every tiebreaker or the plan trades a hit
        /// for comfort somewhere else - the whole promise is that it never does. </summary>
        public readonly float HitPenalty;

        /// <summary> How much room beyond comfort is still worth preferring. </summary>
        public readonly float OpennessWeight;

        /// <summary> How much a good place in the frame is worth. </summary>
        public readonly float CameraBiasWeight;

        /// <summary> Where in the frame that is. </summary>
        public readonly float CameraSweetSpot;

        /// <summary> How far the seeded drift may pull the route. </summary>
        public readonly float WanderWeight;

        /// <summary> How long that drift takes to turn, in level seconds. </summary>
        public readonly float WanderPeriod;

        /// <summary> How many megabytes of grid and cost the bake may hold. The stride is raised until
        /// the level fits, so this is a hard ceiling rather than an intention. </summary>
        public readonly int MaxMemoryMb;

        /// <summary> Frames between two verification steps. 1 verifies every frame, which is what the
        /// promise is worth on a desktop; a phone raises it and gets a weaker one. </summary>
        public readonly int VerifyStride;

        /// <summary> How many slots before a verified hit the first hypothesis re-plans from. Each
        /// further one reaches this much further back again. </summary>
        public readonly int RepairSlotsBefore;

        /// <summary> How far back that widening may reach. </summary>
        public readonly int RepairSlotsBeforeMax;

        /// <summary> How many slots after it the repair pass re-plans to. </summary>
        public readonly int RepairSlotsAfter;

        /// <summary> How many different hypotheses a window may be tried with. </summary>
        public readonly int MaxRepairPasses;

        /// <summary> How long one window may be worked on, in milliseconds of bake time. </summary>
        public readonly int RepairWindowMs;

        /// <summary> Whether the repair pass may spend the dash. </summary>
        public readonly bool RepairWithDash;

        /// <summary> Print one line per bake naming what each phase took. </summary>
        public readonly bool Diagnostics;

        public WarmRuntimeSettings(int2 resolution, int preferredStride, int sweepSubSamples,
            bool planWithDash, int smoothPasses, float smoothWeight, float relaxStep, float stepBias,
            float influenceRadius,
            bool useTriangleDistance, float edgeWeight, float samplingMarginRadii, float comfortRadii,
            float hitPenalty, float opennessWeight, float cameraBiasWeight, float cameraSweetSpot,
            float wanderWeight, float wanderPeriod, int maxMemoryMb, int verifyStride,
            int repairSlotsBefore, int repairSlotsBeforeMax, int repairSlotsAfter,
            int maxRepairPasses, int repairWindowMs, bool repairWithDash, bool diagnostics)
        {
            Resolution = resolution;
            PreferredStride = preferredStride;
            SweepSubSamples = sweepSubSamples;
            PlanWithDash = planWithDash;
            SmoothPasses = smoothPasses;
            SmoothWeight = smoothWeight;
            RelaxStep = relaxStep;
            StepBias = stepBias;
            InfluenceRadius = influenceRadius;
            UseTriangleDistance = useTriangleDistance;
            EdgeWeight = edgeWeight;
            SamplingMarginRadii = samplingMarginRadii;
            ComfortRadii = comfortRadii;
            HitPenalty = hitPenalty;
            OpennessWeight = opennessWeight;
            CameraBiasWeight = cameraBiasWeight;
            CameraSweetSpot = cameraSweetSpot;
            WanderWeight = wanderWeight;
            WanderPeriod = wanderPeriod;
            MaxMemoryMb = maxMemoryMb;
            VerifyStride = verifyStride;
            RepairSlotsBefore = repairSlotsBefore;
            RepairSlotsBeforeMax = repairSlotsBeforeMax;
            RepairSlotsAfter = repairSlotsAfter;
            MaxRepairPasses = maxRepairPasses;
            RepairWindowMs = repairWindowMs;
            RepairWithDash = repairWithDash;
            Diagnostics = diagnostics;
        }

        /// <summary> Cells in one slot's grid. </summary>
        public int CellCount => Resolution.x * Resolution.y;
    }
}
