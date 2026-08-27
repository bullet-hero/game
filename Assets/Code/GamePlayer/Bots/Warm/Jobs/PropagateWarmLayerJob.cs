using BH.GamePlayer.Bots.Reflex;
using BH.Shared.Transforms;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace BH.GamePlayer.Bots.Warm.Jobs
{
    // ONE LAYER OF THE WHOLE-LEVEL PLAN, AND THE REASON THE PLAN IS AFFORDABLE AT ALL.
    //
    // The graph the warm bot searches is time-expanded: a node is (slot, cell), and an edge only ever
    // goes from a slot to the NEXT one. A three-minute level at 64x36 and stride 2 is about twelve
    // million nodes, which no Dijkstra is going to walk inside a level load - but a graph whose edges
    // all point one slot forward is a DAG, and a DAG is relaxed one layer at a time with no priority
    // queue at all:
    //
    //     cost[s][c] = cellCost(s, c) + min over c' reachable from c in one slot of cost[s+1][c']
    //
    // Run BACKWARDS from the end of the level, so cost[s][c] means "what it costs to play the rest of
    // the level starting here". The forward walk that turns this into a route then needs no
    // predecessor array - it re-asks this same question one slot at a time - which halves what the
    // bake holds.
    //
    // THE REACHABLE SET IS ABOUT ONE CELL, AND THE BAKE MAKES SURE OF IT rather than hoping. The
    // stride is RESOLVED from the level's own camera so that one slot is one cell diagonal of walking
    // (WarmMath.StrideForCell), which is what keeps the min above a small kernel rather than a search
    // - and what makes this an IJobParallelFor with no heap, no scratch and no serial section. A bake
    // whose reach spanned dozens of cells would need a Dijkstra and would cost hundreds of times as
    // much; one whose reach fell SHORT of a cell could not move at all, which is the failure the
    // resolved stride exists to prevent.
    //
    // THE KERNEL IS BUILT IN WORLD SPACE, NEVER IN CELLS, because the camera moves and zooms between
    // two slots: cell c of this slot and cell c of the next are different places. Every candidate is
    // resolved through the NEXT slot's own camera, so a plan cannot drift with a camera it already
    // accounted for.
    //
    // WHAT IT DELIBERATELY DOES NOT MODEL: the dash. A dash has a cooldown, a cooldown is a state
    // dimension, and multiplying every layer of a whole-level DP by it is exactly the memory this
    // design cannot afford. The repair pass spends the dash over a window small enough to pay for it.

    // THE GATE IS A DEBUGGING SWITCH, AND THIS JOB OBEYS IT LIKE EVERY OTHER ONE. `BH_USE_BURST` is
    // renamed out in ProjectSettings because Burst-compiled code is what a debugger cannot step into.
    // The difference is not small here: this job runs once per slot per bake, thousands of times, and
    // the whole 15-60 s budget is written against the compiled figure. A SHIPPED BUILD HAS BURST ON.
#if BH_USE_BURST
    [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low,
        Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
    public struct PropagateWarmLayerJob : IJobParallelFor
    {
        /// <summary> Every slot's clearance grid, one after another. </summary>
        [ReadOnly] public NativeArray<int> Grids;

        // WRITTEN AND READ IN ONE ARRAY, which is why the restriction is disabled: this job writes
        // [SlotBase, SlotBase + CellCount) and reads [NextBase, NextBase + CellCount), two disjoint
        // ranges of the same buffer. The safety system cannot see that they are disjoint - it only
        // knows the write index is not the loop index.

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

        // THE THREE GRACE TERMS, and they are what stops a plan freezing in an open stretch. Comfort
        // is a ceiling, so without them every reachable cell in open space ties and the trace picks
        // whichever the scan reached first - which is a corner, and reads as the bot standing still.
        // See WarmMath.GraceReward for what each one does and why the whole of them is bounded.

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

        // THE DISC IS TESTED, NOT THE BOX. KernelCells bounds the scan and the length test inside it
        // is what actually decides reachability - a square kernel would let the plan cut corners the
        // avatar cannot, by up to a factor of root two, and every one of those is a waypoint the
        // follower then fails to reach on time.
        //
        // A CANDIDATE IS ALWAYS FOUND, because offset zero is always inside the disc: standing still
        // is a legal move in every slot. So there is no "nothing reachable" branch and no infinity to
        // propagate - the plan degrades into staying put, which is exactly what it should do where
        // there is nowhere better to be.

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
