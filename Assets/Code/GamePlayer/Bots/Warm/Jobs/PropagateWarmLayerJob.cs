using BH.GamePlayer.Bots.Reflex;
using BH.SDK.Transforms;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace BH.GamePlayer.Bots.Warm.Jobs
{
    // One layer of the whole-level plan: a DAG relaxed BACKWARDS one slot at a time, no priority queue
    // (WARM_BOT.md, "Plan"). The stride is RESOLVED so reach is about one cell (WarmMath.StrideForCell); the
    // kernel is in WORLD space through the NEXT slot's camera. The dash is NOT modelled (cooldown = state).

    // Gated on BH_USE_BURST like every job here (a debugger cannot step into Burst code). The bake budget
    // is written against the compiled figure, and a shipped build has Burst on.
#if BH_USE_BURST
    [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low,
        Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
    public struct PropagateWarmLayerJob : IJobParallelFor
    {
        /// <summary> Every slot's clearance grid, one after another. </summary>
        [ReadOnly] public NativeArray<int> Grids;

        // Written AND read in one array, so the restriction is off: [SlotBase, +CellCount) is written and
        // [NextBase, +CellCount) read, disjoint ranges the safety system cannot see to be disjoint.

        /// <summary> Every slot's cost-to-end, one after another. </summary>
        [NativeDisableParallelForRestriction] public NativeArray<float> Costs;

        /// <summary> Where this slot's cells start in both arrays. </summary>
        [ReadOnly] public int SlotBase;

        /// <summary> Where the NEXT slot's costs start, or a negative for the last slot, which has
        /// nothing after it to pay for. </summary>
        [ReadOnly] public int NextBase;

        [ReadOnly] public int2 Resolution;

        /// <summary> The camera this slot's grid is addressed in. </summary>
        [ReadOnly] public RectTransform2D Camera;

        /// <summary> The camera the next slot's is. </summary>
        [ReadOnly] public RectTransform2D NextCamera;

        /// <summary> How far the avatar can travel in one slot, in world units. </summary>
        [ReadOnly] public float Reach;

        /// <summary> Cells the kernel spans on each axis, derived from <see cref="Reach"/> and this
        /// slot's own cell size by the caller. </summary>
        [ReadOnly] public int2 KernelCells;

        /// <summary> The avatar's own radius this slot, sampling margin already folded in. </summary>
        [ReadOnly] public float AvatarRadius;

        /// <summary> Where clearance saturates. </summary>
        [ReadOnly] public float InfluenceRadius;

        /// <summary> How much the camera border counts as an obstacle, in [0, 1]. </summary>
        [ReadOnly] public float EdgeWeight;

        /// <summary> Clearance that counts as comfortable, in world units. </summary>
        [ReadOnly] public float Comfort;

        /// <summary> What one hit costs the plan. </summary>
        [ReadOnly] public float HitPenalty;

        // The grace terms stop a plan freezing in an open stretch, where comfort is a ceiling and every
        // reachable cell ties. See WarmMath.GraceReward.

        /// <summary> How much room beyond comfort is still worth preferring. </summary>
        [ReadOnly] public float OpennessWeight;

        /// <summary> How much a good place in the frame is worth. </summary>
        [ReadOnly] public float CameraBiasWeight;

        /// <summary> Where in the frame that is. </summary>
        [ReadOnly] public float CameraSweetSpot;

        /// <summary> This slot's drift, hashed from the level's own seed so it replays. </summary>
        [ReadOnly] public float2 WanderDirection;

        /// <summary> How far the drift may pull. </summary>
        [ReadOnly] public float WanderWeight;

        public void Execute(int index)
        {
            var cell = ReflexMath.CellOf(index, Resolution);
            var own = OwnCost(index, cell);

            // The last slot pays for itself and for nothing after it - which is what makes the whole
            // backward relaxation terminate, and what makes "the level ended" cost nothing rather than
            // being an unreachable state.
            if (NextBase < 0)
            {
                Costs[SlotBase + index] = own;
                return;
            }

            Costs[SlotBase + index] = own + BestNext(cell);
        }

        /// <summary> What standing in this cell costs for the length of this slot. </summary>
        private float OwnCost(int index, int2 cell)
        {
            var uv = ReflexMath.CellCentreUv(cell, Resolution);

            var obstacle = ReflexMath.DecodeClearance(Grids[SlotBase + index], InfluenceRadius)
                           - AvatarRadius;

            // The border is read analytically rather than out of the grid, exactly as the reflex
            // bot's collapse does: it is exact in uv, costs nothing per cell and does not quantize.
            var edge = ReflexMath.EdgeClearance(
                ReflexMath.SignedRectDistance(uv, Camera.FullSize) - AvatarRadius,
                EdgeWeight, InfluenceRadius);

            var cost = WarmMath.CellCost(obstacle, math.min(obstacle, edge), Comfort, HitPenalty);

            // SUBTRACTED, NEVER ADDED TO A HIT'S ACCOUNT. Grace is bounded far below one comfort
            // unit, so it reorders cells that already cost the same and cannot reorder a safe cell
            // against a lethal one - which is the whole promise, expressed as an inequality.
            return cost - WarmMath.GraceReward(math.min(obstacle, edge), InfluenceRadius, uv,
                OpennessWeight, CameraBiasWeight, CameraSweetSpot, WanderDirection, WanderWeight);
        }

        // The DISC is tested, not the box: a square kernel cuts corners the avatar cannot, by up to root two.
        // A candidate is always found (offset zero is inside the disc): staying put is a legal move, so
        // there is no "nothing reachable" branch and no infinity to propagate.

        /// <summary> The cheapest rest-of-level reachable from this cell within one slot. </summary>
        private float BestNext(int2 cell)
        {
            var from = ReflexMath.UvToWorld(ReflexMath.CellCentreUv(cell, Resolution), Camera);
            var cellSize = WarmMath.CellSize(Camera.FullSize, Resolution);
            var reachSq = Reach * Reach;

            var best = float.MaxValue;

            for (var dy = -KernelCells.y; dy <= KernelCells.y; dy++)
            for (var dx = -KernelCells.x; dx <= KernelCells.x; dx++)
            {
                var offset = new float2(dx, dy) * cellSize;
                if (math.lengthsq(offset) > reachSq) continue;

                // Resolved through the NEXT slot's camera: the same world point, wherever that
                // slot's grid happens to put it.
                var target = WarmMath.WorldToCell(from + offset, Resolution, NextCamera);
                var cost = Costs[NextBase + ReflexMath.CellIndex(target, Resolution)];

                best = math.min(best, cost);
            }

            return best;
        }
    }
}
