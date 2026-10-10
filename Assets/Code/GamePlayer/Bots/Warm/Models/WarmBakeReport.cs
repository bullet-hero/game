namespace BH.GamePlayer.Bots.Warm.Models
{
    // What the bake is willing to promise. PlanHits is what the coarse grid thought, VerifiedHits what
    // the real avatar against the real narrowphase found; the PAIR is the diagnostic (plan 0 / verified 3
    // = grid too coarse; plan 3 / verified 3 = no clean line exists).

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

        // PlanHits is the DP's cost-to-end at the start cell, so it says a clean line EXISTS; these two
        // count the waypoints actually produced: StandHits = lethal waypoint cells, CrossHits = legs
        // the DP never charges. WARM_BOT.md, "The route's own hit counts".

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
