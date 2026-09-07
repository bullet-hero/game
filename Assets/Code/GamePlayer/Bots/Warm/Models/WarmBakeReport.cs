namespace BH.GamePlayer.Bots.Warm.Models
{
    // WHAT THE BAKE IS WILLING TO PROMISE, said out loud. The bot's whole selling point is zero
    // damage, and a bake that could not deliver it must not be indistinguishable from one that could
    // - so the count that survived verification travels with the route and is logged next to how the
    // plan was shaped.
    //
    // TWO HIT COUNTS, NOT ONE, AND THE PAIR IS THE DIAGNOSTIC. PlanHits is what the coarse grid
    // thought; VerifiedHits is what replaying the real avatar against the real narrowphase actually
    // found. Plan 0 with Verified 3 means the grid is too coarse for this level - the cells are wider
    // than the gaps. Plan 3 with Verified 3 means the level genuinely has no clean line through it,
    // which is a different problem with a different answer, and only the pair separates them.

    /// <summary> What one bake did, and what it is willing to claim. </summary>
    public readonly struct WarmBakeReport
    {
        /// <summary> Frames between planning slots, AFTER the memory cap had its say. </summary>
        public readonly int Stride;

        /// <summary> Planning slots the level was cut into. </summary>
        public readonly int Slots;

        /// <summary> Whether the memory cap forced a coarser plan than the author asked for. A
        /// coarser plan is a weaker promise, and this is what says so. </summary>
        public readonly bool StrideRaised;

        /// <summary> Hits the plan itself expected, off the grid alone. </summary>
        public readonly int PlanHits;

        /// <summary> Hits that survived the exact replay - the honest number. </summary>
        public readonly int VerifiedHits;

        /// <summary> Stretches that had to be re-planned at all. </summary>
        public readonly int RepairWindows;

        /// <summary> Hypotheses tried across all of them. More than one per window means the first
        /// answer was not good enough; equal to windows means every stretch was solved first try. </summary>
        public readonly int RepairPasses;

        /// <summary> Slots the kept route spends the dash on. Zero on a level with no hard place
        /// in it is ordinary; zero on a level the bot is hit on means the dash is not reaching the
        /// plan at all, which is a defect rather than a tuning question. </summary>
        public readonly int Dashes;

        /// <summary> Milliseconds spent building and rasterizing the level. </summary>
        public readonly double SweepMs;

        /// <summary> Milliseconds spent relaxing the plan over those grids. </summary>
        public readonly double PlanMs;

        /// <summary> Milliseconds spent replaying the route against real geometry. </summary>
        public readonly double VerifyMs;

        /// <summary> Milliseconds spent re-planning around what the replay found. </summary>
        public readonly double RepairMs;

        // WHAT THE ROUTE COSTS, AS AGAINST WHAT THE FIELD HOPED FOR. PlanHits is the DP's
        // cost-to-end at the start cell, read before the forward walk and before the refinement -
        // so it says whether a clean line EXISTS, not whether the one built is clean. These two
        // count the waypoints that were actually produced.
        //
        // StandHits are waypoints whose own cell is lethal - what the plan should already have
        // avoided. CrossHits are LEGS: the straight line between two waypoints, which the DP never
        // charges at all, since it costs the cell a route stands in and the cell it moves to but
        // nothing in between. Which of the two carries the count is what separates "the field is
        // blind about where the route stops" from "the field is blind about how it gets there".

        /// <summary> Waypoints standing in a cell the plan itself calls lethal. </summary>
        public readonly int RouteStandHits;

        /// <summary> Legs whose crossing passes through a lethal cell while both of its ends are
        /// clear - the case nothing in the cost field can see. </summary>
        public readonly int RouteCrossHits;

        public WarmBakeReport(int stride, int slots, bool strideRaised, int planHits,
            int verifiedHits, int repairWindows, int repairPasses, int dashes, double sweepMs,
            double planMs, double verifyMs, double repairMs,
            int routeStandHits = 0, int routeCrossHits = 0)
        {
            RouteStandHits = routeStandHits;
            RouteCrossHits = routeCrossHits;
            Stride = stride;
            Slots = slots;
            StrideRaised = strideRaised;
            PlanHits = planHits;
            VerifiedHits = verifiedHits;
            RepairWindows = repairWindows;
            RepairPasses = repairPasses;
            Dashes = dashes;
            SweepMs = sweepMs;
            PlanMs = planMs;
            VerifyMs = verifyMs;
            RepairMs = repairMs;
        }

        /// <summary> Whether the route kept the promise the bot is chosen for. </summary>
        public bool IsClean => VerifiedHits == 0;

        /// <summary> Everything the bake cost, in milliseconds. </summary>
        public double TotalMs => SweepMs + PlanMs + VerifyMs + RepairMs;

        public override string ToString()
            => $"stride {Stride}{(StrideRaised ? " (raised)" : string.Empty)} slots {Slots} " +
               $"| hits plan {PlanHits} route {RouteStandHits}+{RouteCrossHits} " +
               $"verified {VerifiedHits} " +
               $"| repair {RepairWindows} windows, {RepairPasses} hypotheses " +
               $"| dashes {Dashes} " +
               $"| ms sweep {SweepMs:0} plan {PlanMs:0} verify {VerifyMs:0} repair {RepairMs:0} " +
               $"total {TotalMs:0}";
    }
}
