using BH.GamePlayer.Bots.Reflex;
using BH.GamePlayer.Bots.Reflex.Models;
using BH.GamePlayer.Utils;
using BH.SDK.Transforms;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace BH.GamePlayer.Bots.Reflex.Jobs
{
    // Where to stand, out of the collapsed grid: one serial reduction (the comparison is lexicographic and
    // the pass costs less than scheduling a parallel one). Reachability is a HARD filter, the dash disc
    // the same question with the dash spent. Every distance is in WORLD units: a uv radius is an ellipse.

    // Gated on BH_USE_BURST like every job here: Burst code is what a debugger cannot step into -
    // NOT for the VFX bug that BuildInstancesJob's TODO blamed for years, which is fixed - so a job
    // that ignores the define cannot be stepped into. REFLEX_BOT.md section 5: 22 ms managed, 0.6 compiled.
#if BH_USE_BURST
    [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low,
        Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
    public struct PickReflexTargetJob : IJob
    {
        [ReadOnly] public NativeArray<float> Collapsed;
        [ReadOnly] public NativeArray<int> FirstHit;

        // What a route costs (RouteClearanceGridJob): how far a cell really is, and whether getting
        // there passes through something lethal.
        [ReadOnly] public NativeArray<float> RouteCost;
        [ReadOnly] public NativeArray<float> RouteDistance;
        [ReadOnly] public NativeArray<int> RouteFrom;

        /// <summary> The head slot's camera - the grid is addressed in its space. </summary>
        [ReadOnly] public RectTransform2D CameraTransform;

        [ReadOnly] public int2 Resolution;
        [ReadOnly] public int SlotCount;

        [ReadOnly] public float2 AvatarPosition;

        /// <summary> The cell the wave started from, so a route can be walked back to its first step. </summary>
        [ReadOnly] public int2 AvatarCell;

        /// <summary> Where the bot was already heading, in WORLD space, so that the camera moving
        /// under it is not itself a reason to change its mind. </summary>
        [ReadOnly] public float2 PreviousTarget;

        [ReadOnly] public bool HasPrevious;

        [ReadOnly] public float WalkRadius;

        // What may COMPETE, not how far the avatar walks: candidates are cell CENTRES, so a filter narrower
        // than a cell admits only the avatar's own. Floored at MinReachCells; WalkRadius stays the
        // physical number every estimate of TIME reads.

        /// <summary> Radius a cell must fall inside to be considered at all. </summary>
        [ReadOnly] public float ReachRadius;

        // Where in the safe region to stand: above Comfort only distance decides, and the nearest safe
        // cell presses against the danger. Neighbours are folded into the SCORE (an erosion of the safe
        // region); raw clearance, FirstHit and everything reported stay as measured. REFLEX_BOT.md s4.

        /// <summary> Cells around a candidate folded into its score. Zero restores the old scoring. </summary>
        [ReadOnly] public int ErodeCells;

        /// <summary> Whether the dash is refused over where it would land. </summary>
        [ReadOnly] public bool DashLanding;

        /// <summary> The unit heading emitted last tick, or zero. </summary>
        [ReadOnly] public float2 Heading;

        // Just hit: the knockback relocated the bot and DamageTimeout makes the next collision free. This
        // makes the dash CHEAPER (urgency stops discounting, reach dash stops waiting), not the bot
        // braver. REFLEX_BOT.md section 4.

        /// <summary> Whether the bot is inside the grace window after a hit. </summary>
        [ReadOnly] public bool Recovering;

        // A dash is not a lunge: AvatarController re-reads `direction` every frame and falls back to the
        // idle angle only with NO input, so the bot must never emit an empty vector mid-dash.

        /// <summary> Whether a dash is already in flight this tick. </summary>
        [ReadOnly] public bool InDash;

        [ReadOnly] public float DashRadius;

        // A dash always travels dashSpeed * dashTime (direction is a throttle): the chosen cell is only
        // the BEARING, and the landing point is somewhere else - what DashLanding evaluates.

        /// <summary> World units a dash covers, start to finish. </summary>
        [ReadOnly] public float DashTravel;

        [ReadOnly] public bool CanDash;

        /// <summary> Whether the horizon behind this decision is full. A dash is a blind commitment
        /// for its whole length, so it is never taken on a ring that is still refilling. Frozen
        /// counts as warm: the whole future is known, there is simply none of it. </summary>
        [ReadOnly] public bool IsHorizonFull;

        // Clearance beyond this is not an improvement. It saturates the SCORE only; Collapsed and the
        // reported Clearance stay true. Ties fall through to distance, i.e. "stay where you are".
        [ReadOnly] public float Comfort;

        // Where the bot drifts when nothing is making it go anywhere. Only ever breaks ties between
        // cells that are ALREADY comfortable, so it cannot talk the bot into anything.
        [ReadOnly] public float2 WanderDirection;
        [ReadOnly] public float WanderWeight;

        /// <summary> Fraction of full speed the bot moves at while it is only wandering. Strolling is
        /// the point; sprinting between equally safe places is what it replaced. </summary>
        [ReadOnly] public float WanderSpeed;

        /// <summary> How strongly where-in-the-frame a cell sits breaks ties between comfortable cells.
        /// Same tier as the wander drift, and for the same reason: it may decide between equals and
        /// nothing more. </summary>
        [ReadOnly] public float CameraBiasWeight;

        /// <summary> Where in the frame the bot would rather idle, 0 at the camera's centre and 1 at
        /// its border. </summary>
        [ReadOnly] public float CameraSweetSpot;

        [ReadOnly] public float SwitchMargin;

        /// <summary> How far from the previous target the hysteresis bonus still reaches, in world
        /// units. A bonus applied to ONE cell flickers at that cell's own boundary; a bonus that
        /// fades over a radius does not. </summary>
        [ReadOnly] public float HoldRadius;

        [ReadOnly] public float Deadband;

        /// <summary> Inside this distance the bot tapers off instead of running at full speed. It is
        /// what stops the overshoot-flip-overshoot cycle that reads as twitching. </summary>
        [ReadOnly] public float ArriveRadius;

        [ReadOnly] public float DashGainThreshold;

        /// <summary> The window the reach radii were measured over, so a distance can be turned back
        /// into the TIME it takes to cover. </summary>
        [ReadOnly] public float HorizonSeconds;

        /// <summary> How near a hit has to be before the escape dash is spent on it, in slots. One is
        /// the last tick at which a dash still lands in time. </summary>
        private const int LastSlotToDash = 1;

        /// <summary> How far around the avatar the alarm looks, in cells. </summary>
        [ReadOnly] public int AlarmRadius;

        /// <summary> How much of the time left the bot is willing to spend walking before it decides
        /// walking will not do. Below 1 so it commits with a margin rather than at the last frame. </summary>
        [ReadOnly] public float DashUrgency;

        /// <summary> How much real time one slot of the window covers, so a FirstHit index can be
        /// compared against the dash's invulnerability window. </summary>
        [ReadOnly] public float SecondsPerSlot;

        [ReadOnly] public float DashInvulnerability;

        [WriteOnly] public NativeReference<ReflexDecision> Result;

        public void Execute()
        {
            Result.Value = ReflexDecision.None;
            if (Collapsed.Length == 0 || !ReflexMath.IsUsableCamera(CameraTransform)) return;

            // The incumbent's bonus FADES with distance: a single-cell bonus does nothing for two
            // neighbours trading the argmax.
            var hasHold = HasPrevious && HoldRadius > 0f;
            var avatarFirstHit = AvatarFirstHit();

            // The veto is real, lifted when the bot's OWN ground is threatened. Read off FirstHit, never the
            // clearance: the border is folded into it, so on a scroller the test would be true every frame.
            // Both wrong versions cost 43 points of weathergirl: REFLEX_BOT.md section 4.
            var cornered = avatarFirstHit != int.MaxValue;

            var walk = Candidate.None;
            var dash = Candidate.None;

            // The last resort, the only candidate that ignores the veto: every route crosses something
            // lethal while the bot's ground is clear, and "which gets hit LATEST" still means something.
            var desperate = Candidate.None;

            var dashReach = math.max(DashRadius, ReachRadius);
            var hasRoutes = RouteDistance.Length == Collapsed.Length;

            // Over the cells EXAMINED (see the window below): they tell "nowhere is safe" from "could not
            // get to the safe place", and the window is drawn around what the bot could reach.
            var safeCells = 0;
            var bestAnywhere = float.MinValue;

            // Only the cells the reach filter could accept (ReflexMath.ReachWindow): it used to pay for
            // 576 cells to keep about two hundred.
            ReflexMath.ReachWindow(AvatarCell, dashReach, CameraTransform.FullSize, Resolution,
                out var lo, out var hi);

            for (var cellY = lo.y; cellY <= hi.y; cellY++)
            for (var cellX = lo.x; cellX <= hi.x; cellX++)
            {
                var scanCell = new int2(cellX, cellY);
                var index = ReflexMath.CellIndex(scanCell, Resolution);

                var anywhere = Collapsed[index];
                if (anywhere > 0f) safeCells++;
                bestAnywhere = math.max(bestAnywhere, anywhere);

                var cellUv = ReflexMath.CellCentreUv(scanCell, Resolution);
                var point = ReflexMath.UvToWorld(cellUv, CameraTransform);

                // Two distances: walking follows the route, a DASH is a straight burst and is measured
                // straight - along a detour it would lose the "jump through it with i-frames" move.
                var straight = math.distance(point, AvatarPosition);
                var route = hasRoutes ? RouteDistance[index] : straight;
                if (math.min(route, straight) > dashReach) continue;

                // One lethal cell on the way costs more than crossing the whole grid, so this is
                // simply "does the cheapest way there pass through anything".
                var blocked = hasRoutes && RouteCost[index] >= RouteClearanceGridJob.BlockCost;

                var clearance = Collapsed[index];
                var roomy = ErodeCells > 0 ? Eroded(index) : clearance;
                // Not gated on `roomy > 0f`: hold lifts both sides of IsBetter's `scoreA <= 0` rung, yet
                // gating it measured worse (16 -> 22): the flicker it stops costs more. REFLEX_BOT.md s5.
                var hold = hasHold
                    ? SwitchMargin * math.saturate(1f - math.distance(point, PreviousTarget) / HoldRadius)
                    : 0f;

                var distance = straight;

                // Both preferences apply to COMFORTABLE cells only, and only within the honest walk radius:
                // above Comfort they are the whole decision, and beyond the walk they would hand it to cells
                // it spends seconds crossing to. A cell past the walk wins only by being CLEARER (section 4).
                var wander = 0f;
                var framing = 0f;
                if (roomy >= Comfort && straight <= WalkRadius)
                {
                    framing = CameraBiasWeight * ReflexMath.CameraBias(cellUv, CameraSweetSpot);
                    if (distance > math.EPSILON)
                        wander = WanderWeight * math.dot((point - AvatarPosition) / distance,
                            WanderDirection);
                }

                var score = math.min(roomy, Comfort) + hold + wander + framing;

                // The path check runs ONLY on a candidate that would otherwise win (near free). A DASH is
                // exempt while it grants i-frames: crossing a lethal band is what a dash is for.
                if (straight <= dashReach && (cornered || DashInvulnerability > 0f || !blocked))
                {
                    var burst = new Candidate(true, point, clearance, score, FirstHit[index],
                        straight);
                    if (burst.IsBetterThan(dash)) dash = burst;
                }

                // The route is cell-quantised and the avatar is not: the larger of the two distances keeps
                // a detour when there is one and the honest sub-cell distance when there is not.
                if (route <= ReachRadius && (cornered || !blocked))
                {
                    var step = new Candidate(true, point, clearance, score, FirstHit[index],
                        math.max(route, straight));
                    if (step.IsBetterThan(walk)) walk = step;
                }

                if (straight <= dashReach)
                {
                    var last = new Candidate(true, point, clearance, score, FirstHit[index],
                        straight);
                    if (last.IsBetterThan(desperate)) desperate = last;
                }
            }

            // Walking first, then a dash, then the least bad place the bot cannot get to cleanly.
            var reachable = walk.Valid ? walk : dash.Valid ? dash : desperate;
            if (!reachable.Valid) return;

            // Reason one: the best place to stand cannot be walked to at all. ONLY WHILE NOTHING IS
            // COMING: a reach dash spends the cooldown the escape dash needs (REFLEX_BOT.md section 4).
            var settledGround = avatarFirstHit == int.MaxValue;
            // `IsHorizonFull` gates the DESTINATION, not only the button: on a refilling ring the bot would
            // otherwise aim at a cell only a dash reaches, then decline to dash and walk there.
            var dashForReach = CanDash && IsHorizonFull && (settledGround || Recovering)
                               && dash.Valid && walk.Valid
                               && dash.Distance > ReachRadius
                               && dash.Score > walk.Score + DashGainThreshold;

            // The second reason, and the only one that needs i-frames: something hits the cell the bot STANDS
            // IN. Asked about the cell, not the destination (picked to be hit late), at the LAST moment (one
            // slot out): spending i-frames early leaves the real hit uncovered. REFLEX_BOT.md section 4.
            var dashToAvoid = CanDash && DashInvulnerability > 0f
                                      && avatarFirstHit <= LastSlotToDash
                                      && avatarFirstHit * SecondsPerSlot <= DashInvulnerability;

            var chosen = dashForReach ? dash : reachable;

            // Reason two: the target IS walkable, just not in the time left. Asking only "can I reach it
            // at all" made the bot hoard a cooldown it had every reason to spend.
            var secondsToImpact = SecondsToImpact(avatarFirstHit);
            var secondsToWalk = SecondsToCover(chosen.Distance);
            // Not for a gap shorter than the dash: a dash cannot STOP, so the arrival taper is off where
            // it was needed. No dead-zone guard: DashInvulnerabilityTime equals DashCooldown, and the one
            // frame left (AvatarMovement.ExposedSinceDash) is not representable in slots (REFLEX_BOT.md s4).
            var dashForTime = CanDash
                              && secondsToWalk > secondsToImpact * (Recovering ? 1f : DashUrgency)
                              && (Recovering || chosen.Distance >= DashTravel * 0.5f);

            var reason = ReflexDashReason.None;
            if (dashForReach) reason = ReflexDashReason.Reach;
            else if (dashToAvoid) reason = ReflexDashReason.Escape;
            else if (dashForTime) reason = ReflexDashReason.Time;

            var dashPressed = IsHorizonFull && reason != ReflexDashReason.None;


            // The refinement obeys the SAME reachability filter as the argmax: "clearer nearby" is often the
            // unreachable cell past the disc. Excluding those keeps the result inside the disc, no clamp.
            var reach = dashForReach ? math.max(DashRadius, ReachRadius) : ReachRadius;
            var target = chosen.Clearance >= Comfort
                ? chosen.Point
                : RefineTarget(chosen.Point, reach);

            // Steer along the route, not at the destination: heading at a target the route bends around is
            // heading into it. A dash aims straight. The lookahead is WalkRadius, a deliberate no-op - one
            // cell diagonal turns it on and measured worse (REFLEX_BOT.md section 7).

            var steer = hasRoutes && !dashForReach
                ? RouteStep(chosen.Point, WalkRadius, target)
                : target;

            // The DISTANCE stays the route's, so the arrival taper still knows how far there is to go
            // even while the bot is aimed at an intermediate point close by.
            var toSteer = steer - AvatarPosition;
            var travel = chosen.Distance;
            var bearing = math.length(toSteer);
            var unit = bearing > math.EPSILON ? toSteer / bearing : float2.zero;

            // NEVER STAND STILL INSIDE SOMETHING: deep inside a collider every cell ties and the nearest is
            // the one the bot stands in, landing in the deadband. Steer by the drift: any motion beats none.
            var escaping = cornered && travel <= Deadband
                                    && math.lengthsq(WanderDirection) > math.EPSILON;
            if (escaping)
            {
                unit = math.normalize(WanderDirection);
                target = AvatarPosition + unit * WalkRadius;
            }

            // A target it cannot stop at is CIRCLED, never bounced between: a dash has no taper, so aiming
            // closer than one dash step overshoots. A RAMP, not a switch: CLOSENESS x OVERSHOOT, both
            // continuous, because the side flips per frame where the target is straight ahead or behind.
            if (InDash && bearing > math.EPSILON && bearing < ArriveRadius
                && math.lengthsq(Heading) > math.EPSILON)
            {
                var heading = math.normalize(Heading);
                var tangent = new float2(-heading.y, heading.x);
                if (math.dot(tangent, unit) < 0f) tangent = -tangent;

                // Quadratic: zero AT the boundary (no step there), three quarters in by half the radius
                // (decisive). The shape makes it continuous; the curvature keeps it decisive.
                var reached = math.saturate(bearing / ArriveRadius);
                var closeness = 1f - reached * reached;
                var overshoot = math.saturate(-math.dot(heading, unit));
                var turn = closeness * overshoot;

                var blended = math.lerp(unit, tangent, turn);
                if (math.lengthsq(blended) > math.EPSILON) unit = math.normalize(blended);
            }

            // NOTHING TO STEER TOWARDS IS STILL NOT A REASON TO EMIT NOTHING. Sitting on the target
            // leaves `unit` at zero, and zero mid-dash is what hands the avatar back to its idle
            // angle - so the drift takes over, exactly as it does for a bot boxed inside a collider.
            if (InDash && math.lengthsq(unit) <= math.EPSILON
                       && math.lengthsq(WanderDirection) > math.EPSILON)
                unit = math.normalize(WanderDirection);

            // A dash the bot is not going anywhere with is not taken (direction is a THROTTLE too). The
            // deadband is an animation decision, paid only on settledGround: when something is due, stop
            // posing and start dodging (the arena ships a world unit of it). REFLEX_BOT.md section 4.
            var stillness = settledGround ? Deadband : 0f;

            // The landing is asked about the vector that actually LEAVES this function (after escaping, the
            // tangent and the zero-vector fallback). Cornered RELAXES the bar but keeps the floor: a dash out
            // of somewhere lethal must buy DashGainThreshold. Both refutations: REFLEX_BOT.md section 4/5.
            if (DashLanding && dashPressed && bearing > math.EPSILON)
            {
                var landing = SampleCollapsed(AvatarPosition + unit * DashTravel);
                var standing = Collapsed[AvatarIndex()];

                if (landing < (cornered || Recovering ? standing : 0f))
                {
                    dashPressed = false;
                    reason = ReflexDashReason.None;
                }
            }

            var wantsToTravel = escaping || (travel > stillness && math.lengthsq(unit) > 0f);
            dashPressed &= wantsToTravel;

            // Length is meaningful: AvatarController does not normalize, so a short vector is a slow step
            // (how the bot lands on a target). A dash is never tapered, and InDash keeps it so for ALL of it.
            var speed = dashPressed || escaping || InDash
                ? 1f
                : ReflexMath.ArrivalMagnitude(travel, ArriveRadius, stillness);

            // Strolling whenever there is nothing to run from, judged by where the bot IS, not where it is
            // going: anything arriving on its own ground cancels the stroll.
            if (!dashPressed && settledGround && chosen.Clearance >= Comfort)
                speed = math.min(speed, WanderSpeed);

            var direction = unit * speed;

            Result.Value = new ReflexDecision(true, target, direction, dashPressed,
                dashPressed ? reason : ReflexDashReason.None, chosen.Clearance, SlotCount,
                secondsToImpact, false, safeCells, bestAnywhere);
        }

        // Off the grid is NEUTRAL, not lethal: outside the camera the view clamp pulls the avatar back, and
        // "lethal" would forbid every dash aimed near the border of a scroller.

        // The four-neighbourhood, not the eight: a diagonal touches only at a corner, and counting it
        // over-erodes the diagonals. Cells off the grid are skipped.

        /// <summary> A cell's clearance with its neighbours' folded in, for scoring only. </summary>
        private float Eroded(int index)
        {
            var cell = ReflexMath.CellOf(index, Resolution);
            var worst = Collapsed[index];

            for (var r = 1; r <= ErodeCells; r++)
            {
                if (cell.x - r >= 0) worst = math.min(worst, Collapsed[index - r]);
                if (cell.x + r < Resolution.x) worst = math.min(worst, Collapsed[index + r]);
                if (cell.y - r >= 0) worst = math.min(worst, Collapsed[index - r * Resolution.x]);
                if (cell.y + r < Resolution.y) worst = math.min(worst, Collapsed[index + r * Resolution.x]);
            }

            return worst;
        }

        /// <summary> The cell the avatar is standing in. </summary>
        private int AvatarIndex() => ReflexMath.CellIndex(ReflexMath.ClampCell(AvatarCell, Resolution),
            Resolution);

        // Off the grid is NEUTRAL, not lethal: outside the camera the view clamp pulls the avatar back, and
        // "lethal" would forbid every dash aimed near the border of a scroller.

        // Read at the NEAREST cell: bilinear reads plus a sub-cell search measured worse (REFLEX_BOT.md
        // section 4) - interpolation narrows an error the decisions were not losing to.

        /// <summary> The collapsed window at a world point, or zero off the grid. </summary>
        private float SampleCollapsed(float2 point)
        {
            var uv = ReflexMath.WorldToUv(point, CameraTransform);
            if (uv.x < 0f || uv.y < 0f || uv.x > 1f || uv.y > 1f) return 0f;

            var cell = ReflexMath.ClampCell(ReflexMath.UvToCell(uv, Resolution), Resolution);
            return Collapsed[ReflexMath.CellIndex(cell, Resolution)];
        }

        /// <summary> How long before the cell the avatar is standing in turns lethal. </summary>
        private float SecondsToImpact(int firstHit)
            => firstHit == int.MaxValue ? float.PositiveInfinity : firstHit * SecondsPerSlot;

        /// <summary> How long walking that far takes, expressed through the reach the horizon was
        /// measured with rather than through a speed this job would otherwise have to be handed. </summary>
        private float SecondsToCover(float distance)
        {
            if (WalkRadius <= math.EPSILON || HorizonSeconds <= 0f) return float.PositiveInfinity;
            return distance / WalkRadius * HorizonSeconds;
        }

        // The first step of a route, what the bot can act on: walked back from the destination until one
        // step remains, so a straight route returns the destination and a bent one the bend.

        /// <summary> A point about <paramref name="lookahead"/> along the route to
        /// <paramref name="destination"/>, or <paramref name="fallback"/> when there is no route. </summary>
        private float2 RouteStep(float2 destination, float lookahead, float2 fallback)
        {
            if (RouteFrom.Length != Collapsed.Length) return fallback;

            var uv = ReflexMath.WorldToUv(destination, CameraTransform);
            if (uv.x < 0f || uv.y < 0f || uv.x > 1f || uv.y > 1f) return fallback;

            var index = ReflexMath.CellIndex(
                ReflexMath.ClampCell(ReflexMath.UvToCell(uv, Resolution), Resolution), Resolution);

            // Bounded by the cell count: RouteFrom is a tree rooted at the avatar, so it terminates,
            // and the guard is there because a corrupt array must not hang the frame.
            for (var guard = 0; guard < Collapsed.Length; guard++)
            {
                if (RouteDistance[index] <= lookahead) break;
                var previous = RouteFrom[index];
                if (previous < 0) break;
                index = previous;
            }

            return ReflexMath.UvToWorld(
                ReflexMath.CellCentreUv(ReflexMath.CellOf(index, Resolution), Resolution), CameraTransform);
        }

        // The NEIGHBOURHOOD, not the cell: a sample at a cell centre can be ten radii from the avatar, so
        // a small object arrives unseen. The ALARM is made conservative and the FIELD left alone (making
        // the field pessimistic removed gaps the bot threads). REFLEX_BOT.md section 4.

        /// <summary> The earliest slot at which anything lethal reaches the avatar's own neighbourhood.
        /// </summary>
        private int AvatarFirstHit()
        {
            var uv = ReflexMath.WorldToUv(AvatarPosition, CameraTransform);
            if (uv.x < 0f || uv.y < 0f || uv.x > 1f || uv.y > 1f) return int.MaxValue;

            var centre = ReflexMath.ClampCell(ReflexMath.UvToCell(uv, Resolution), Resolution);

            // ALL NINE: the quadrant the body overlaps was measured and cost volcano eleven points. The
            // alarm asks about the region, not where the avatar IS.
            var earliest = int.MaxValue;
            for (var y = -AlarmRadius; y <= AlarmRadius; y++)
            for (var x = -AlarmRadius; x <= AlarmRadius; x++)
            {
                var cell = centre + new int2(x, y);
                if (cell.x < 0 || cell.y < 0 || cell.x >= Resolution.x || cell.y >= Resolution.y)
                    continue;

                earliest = math.min(earliest, FirstHit[ReflexMath.CellIndex(cell, Resolution)]);
            }

            return earliest;
        }

        // A cell centre is a quantized answer: a clearance-weighted centroid of the winner's neighbours
        // slides continuously, so the same decision reads as a course correction, not a twitch.

        // SKIPPED once the winner is comfortable: the top of the field is a plateau, and chasing a point
        // on it is fidgeting. Refine only where the field still has a slope.

        // Candidates are cell centres many avatar radii apart: the bot asks for a REGION, never a POINT.
        // A weighted centroid stays inside the hull of its cells and can never sit BETWEEN two things.
        /// <summary> The chosen cell's centre, pulled towards whichever of its REACHABLE neighbours
        /// are clearer. </summary>
        private float2 RefineTarget(float2 point, float reach)
        {
            var uv = ReflexMath.WorldToUv(point, CameraTransform);
            if (uv.x < 0f || uv.y < 0f || uv.x > 1f || uv.y > 1f) return point;

            var centre = ReflexMath.ClampCell(ReflexMath.UvToCell(uv, Resolution), Resolution);

            // Weights are taken RELATIVE to the least clear neighbour, so the centroid is decided by
            // how the neighbourhood differs rather than by how large its absolute values are - the
            // same reason a gradient is more useful here than a level.
            var reachSq = reach * reach;

            var floor = float.MaxValue;
            for (var y = -1; y <= 1; y++)
            for (var x = -1; x <= 1; x++)
            {
                if (!TryNeighbour(centre + new int2(x, y), reachSq, out _, out var clearance)) continue;
                floor = math.min(floor, math.min(clearance, Comfort));
            }

            var sum = 0f;
            var accumulated = float2.zero;
            for (var y = -1; y <= 1; y++)
            for (var x = -1; x <= 1; x++)
            {
                if (!TryNeighbour(centre + new int2(x, y), reachSq, out var neighbour,
                        out var clearance)) continue;

                // Saturated here too, or the interpolation drags the target towards open space the
                // comparison has already decided it does not want.
                var weight = math.min(clearance, Comfort) - floor;
                if (weight <= 0f) continue;

                sum += weight;
                accumulated += weight * neighbour;
            }

            return sum > 0f ? accumulated / sum : point;
        }

        /// <summary> A neighbouring cell, if it exists and the avatar could actually get to it. </summary>
        private bool TryNeighbour(int2 cell, float reachSq, out float2 point, out float clearance)
        {
            point = default;
            clearance = 0f;
            if (!Inside(cell)) return false;

            point = ReflexMath.UvToWorld(ReflexMath.CellCentreUv(cell, Resolution), CameraTransform);
            if (math.distancesq(point, AvatarPosition) > reachSq) return false;

            clearance = Collapsed[ReflexMath.CellIndex(cell, Resolution)];
            return true;
        }

        private bool Inside(int2 cell)
            => cell.x >= 0 && cell.y >= 0 && cell.x < Resolution.x && cell.y < Resolution.y;

        private readonly struct Candidate
        {
            public readonly bool Valid;
            public readonly float2 Point;

            /// <summary> What the cell is really worth - what the decision reports. </summary>
            public readonly float Clearance;

            /// <summary> What it is COMPARED by: the clearance plus whatever hysteresis it is owed. </summary>
            public readonly float Score;

            public readonly int FirstHit;
            public readonly float Distance;

            public Candidate(bool valid, float2 point, float clearance, float score, int firstHit,
                float distance)
            {
                Valid = valid;
                Point = point;
                Clearance = clearance;
                Score = score;
                FirstHit = firstHit;
                Distance = distance;
            }

            public static Candidate None => default;

            public bool IsBetterThan(in Candidate other)
                => !other.Valid || ReflexMath.IsBetter(Score, FirstHit, Distance,
                    other.Score, other.FirstHit, other.Distance);
        }
    }
}