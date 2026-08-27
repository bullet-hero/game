using BH.GamePlayer.Bots.Reflex;
using BH.GamePlayer.Bots.Reflex.Models;
using BH.GamePlayer.Utils;
using BH.Shared.Transforms;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace BH.GamePlayer.Bots.Reflex.Jobs
{
    // Where to stand, out of the collapsed grid. One serial reduction rather than a parallel one:
    // the grid is a couple of thousand cells, the comparison is lexicographic (so it does not
    // decompose into a plain max), and the whole pass costs less than the scheduling it would take
    // to split it.
    //
    // Reachability is a HARD filter, not a penalty: a cell the avatar cannot get to inside the
    // horizon is not a worse answer, it is not an answer. The dash disc is the same question asked
    // again with the dash spent, which is what makes "dash because I otherwise cannot get there" a
    // comparison rather than a heuristic.
    //
    // Every distance is measured in WORLD units. A radius test in uv would be an ellipse in the
    // world, and the bot would reach further sideways than upwards for no reason it could explain.

    // THE GATE IS A DEBUGGING SWITCH, AND THESE JOBS OBEY IT LIKE EVERY OTHER ONE. Exempting them was
    // tried and reverted: the number it produced was right and the shape was wrong. `BH_USE_BURST` is
    // renamed out in ProjectSettings because Burst-compiled code is what a debugger cannot step into -
    // NOT for the VFX bug that BuildInstancesJob's TODO blamed for years, which is fixed - so a job
    // that ignores the define is a job the author cannot step into on the day they need to.
    //
    // What the exemption measured is worth keeping, because it is the difference between the two
    // configurations and it is enormous: on weathergirl this job costs 2.8 us per cell managed and
    // about a fortieth of that compiled - `raster max 22.20 ms` against `0.56`, on the same 7500-cell
    // tick. A SHIPPED BUILD HAS BURST ON, so a frame budget argued from a define-off measurement is
    // off by a factor of forty. See Docs/Bots/REFLEX_BOT.md.
#if BH_USE_BURST
    [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low,
        Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
    public struct PickReflexTargetJob : IJob
    {
        [ReadOnly] public NativeArray<float> Collapsed;
        [ReadOnly] public NativeArray<int> FirstHit;

        // WHAT A ROUTE COSTS, from RouteClearanceGridJob. These three replaced a straight-line reach
        // disc and a sampled line-of-sight check, and they replaced them with the same answer the two
        // of them were approximating badly: how far this cell really is, and whether getting there
        // means passing through something lethal.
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

        // WHAT MAY COMPETE, WHICH IS NOT THE SAME QUESTION AS HOW FAR THE AVATAR WALKS. Candidates
        // are CELL CENTRES, so a filter narrower than a cell admits exactly one of them - the avatar's
        // own - and the bot stops being able to choose at all. This is that filter, floored at
        // ReflexRuntimeSettings.MinReachCells cells; WalkRadius stays the physical number and is what
        // every estimate of TIME below still reads.

        /// <summary> Radius a cell must fall inside to be considered at all. </summary>
        [ReadOnly] public float ReachRadius;

        // WHERE IN THE SAFE REGION TO STAND, WHICH NOTHING USED TO ASK. Above Comfort every cell's
        // score saturates, so among cells that are safe for the whole window only DISTANCE decides -
        // and the nearest safe cell is, by construction, the one pressed against the danger. The bot
        // therefore lived on the boundary of whatever room it had, and a sweep that ate the boundary
        // caught it in transit. That shape is what every remaining trace shows: the bot knows, it
        // runs, and it is a cell short.
        //
        // Folding the neighbours into the SCORE is a morphological erosion of the safe region, and it
        // costs four reads on a loop that already touched the cell. It changes only where inside the
        // room the bot chooses to be: the raw clearance is what the candidate still carries, so
        // lethality, FirstHit and everything reported stay exactly as measured.

        /// <summary> Cells around a candidate folded into its score. Zero restores the old scoring. </summary>
        [ReadOnly] public int ErodeCells;

        /// <summary> Whether the dash is refused over where it would land. </summary>
        [ReadOnly] public bool DashLanding;

        /// <summary> The unit heading emitted last tick, or zero. </summary>
        [ReadOnly] public float2 Heading;

        // JUST HIT, AND THEREFORE BRIEFLY UNABLE TO BE HIT AGAIN FOR ANYTHING. The knockback window
        // ignores every input including the dash, so by the time the bot can act it has been moved
        // somewhere it did not choose - usually further into whatever hit it - and walking out is what
        // it was already too slow to do. Meanwhile GameSettings.DamageTimeout means the next collision
        // costs no life, so crossing the hazard is free for about a second.
        //
        // So this does not make the bot braver. It makes the dash CHEAPER, for exactly as long as the
        // game is not charging for a mistake: the urgency test stops discounting, the reach dash stops
        // waiting for a quiet moment, and a dash no longer has to be worth half its own travel.

        /// <summary> Whether the bot is inside the grace window after a hit. </summary>
        [ReadOnly] public bool Recovering;

        // A DASH IS NOT A LUNGE. AvatarController's dash branch reads `direction` every frame and only
        // falls back to the idle angle when there is NO input - so the bot keeps steering throughout
        // and loses only the ability to stop. Which means the one thing it must never do mid-dash is
        // emit nothing: the arrival taper shrinking under the deadband hands the avatar an empty
        // vector, and an empty vector is exactly what makes it fly off along whatever angle it
        // happened to be facing. Watched by the author as the bot "flying dumbly forward".

        /// <summary> Whether a dash is already in flight this tick. </summary>
        [ReadOnly] public bool InDash;
        [ReadOnly] public float DashRadius;

        // HOW FAR A DASH ACTUALLY GOES, WHICH IS NOT NEGOTIABLE. AvatarController reads the direction
        // as a throttle, so a dash is emitted at full length by construction (a tapered one covers a
        // fraction of its designed distance and reads as the bot dashing uncontrollably) - which means
        // a dash always travels dashSpeed * dashTime, whatever it was aimed at. The chosen cell is
        // only ever the BEARING; the landing point is somewhere else entirely, and until this was
        // passed in nothing evaluated it.

        /// <summary> World units a dash covers, start to finish. </summary>
        [ReadOnly] public float DashTravel;
        [ReadOnly] public bool CanDash;

        /// <summary> Whether the horizon behind this decision is full. A dash is a blind commitment
        /// for its whole length, so it is never taken on a ring that is still refilling. Frozen
        /// counts as warm: the whole future is known, there is simply none of it. </summary>
        [ReadOnly] public bool IsHorizonFull;

        // Clearance beyond this is not an improvement. It saturates the SCORE only - Collapsed and the
        // reported Clearance stay the true distance, so the debug overlay and every log line still say
        // what the field really holds. Ties then fall through to distance, which resolves to "stay
        // where you are": the whole point.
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

            // The incumbent's bonus FADES with distance from where the bot was already going, rather
            // than applying to exactly one cell. A single-cell bonus does nothing about the case it
            // exists for: two neighbouring cells trading the argmax makes the target flicker across
            // their shared boundary, and the bonus sits on whichever one happens to hold it.
            var hasHold = HasPrevious && HoldRadius > 0f;
            var avatarFirstHit = AvatarFirstHit();

            // THE VETO IS REAL, AND IT IS LIFTED THE MOMENT THE BOT'S OWN GROUND IS THREATENED. Both
            // halves of that were measured on weathergirl and both cost 43 points of the level when
            // they were wrong:
            //
            // - Drop the veto entirely and blocked cells compete on clearance alone, so the bot walks
            //   through things it had a clean way round: 56% -> 13%.
            // - Keep the veto but lift it only while the bot is literally INSIDE something and it is
            //   boxed in - at 3.3 world units a cell is eight avatar radii across, so cells get marked
            //   lethal that the avatar fits through easily, and refusing all of them leaves nowhere to
            //   go: 56% -> 3%.
            //
            // "Something is coming for the cell I am in" is the line that works, and it is not a fudge:
            // a veto exists to stop the bot spending safety it HAS, and it has none once its own ground
            // is going. The route's COST still shapes which way it goes either way - the cheapest route
            // is still the one crossing the fewest lethal cells, and the steering follows it - so what
            // the veto controls is only whether a blocked destination may be WANTED, not how the bot
            // would get there.
            //
            // Read off FirstHit rather than off the collapsed clearance, and that distinction is what
            // keeps a MOVING CAMERA out of it: FirstHit is written from the obstacle term alone, while
            // the clearance folds the border in, so on any fast scroller the avatar's own cell scores
            // negative and this would be true on every single frame for no reason at all.
            var cornered = avatarFirstHit != int.MaxValue;

            var walk = Candidate.None;
            var dash = Candidate.None;

            // The last resort, and the only one that ignores the veto outright. When every route out
            // crosses something lethal AND the bot's own ground is still clear, the veto would leave it
            // with no answer at all - and "which of these gets hit LATEST" is exactly the comparison
            // that still means something there. Accumulated in the same pass, so it costs a struct
            // rather than a second sweep over the grid.
            var desperate = Candidate.None;

            var dashReach = math.max(DashRadius, ReachRadius);
            var hasRoutes = RouteDistance.Length == Collapsed.Length;

            // Over the cells EXAMINED rather than over the whole grid - see the window below.
            // What these two are for is telling "nowhere is safe" apart from "I could not get to the
            // safe place", and the window is drawn exactly around what the bot could get to, so the
            // question they answer is unchanged.
            var safeCells = 0;
            var bestAnywhere = float.MinValue;

            // ONLY THE CELLS THE REACH FILTER COULD POSSIBLY ACCEPT. The filter below already drops
            // everything past `dashReach`, but it did so per cell and after computing the point, both
            // distances and the route cost - so the scan paid full price for 576 cells to keep about
            // two hundred of them. See ReflexMath.ReachWindow; the ROUTE is bounded by the same call, so
            // whatever it leaves outside the box is never read.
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

                // TWO DISTANCES, BECAUSE THE TWO WAYS OF GETTING THERE ARE NOT THE SAME SHAPE.
                // Walking follows the route: a cell ten units away behind a wall is not ten units
                // away, and the disc that said it was is what made "go round the side" a special case
                // instead of the ordinary answer. A DASH does not follow anything - it is a
                // straight-line burst for a fixed time - so it is measured straight, and measuring it
                // along a detour would have quietly removed the whole "jump through it with i-frames"
                // move that levels are built around.
                var straight = math.distance(point, AvatarPosition);
                var route = hasRoutes ? RouteDistance[index] : straight;
                if (math.min(route, straight) > dashReach) continue;

                // One lethal cell on the way costs more than crossing the whole grid, so this is
                // simply "does the cheapest way there pass through anything".
                var blocked = hasRoutes && RouteCost[index] >= RouteClearanceGridJob.BlockCost;

                var clearance = Collapsed[index];
                var roomy = ErodeCells > 0 ? Eroded(index) : clearance;
                var hold = hasHold
                    ? SwitchMargin * math.saturate(1f - math.distance(point, PreviousTarget) / HoldRadius)
                    : 0f;

                var distance = straight;

                // Both preferences apply to COMFORTABLE cells only, where the score has saturated and
                // every candidate ties anyway - so they decide between equals and never between a safe
                // cell and a dangerous one. The drift says which WAY to drift, the framing says where in
                // the frame to end up; they are separate because one is about time and one about place.
                //
                // AND THEY ONLY APPLY WITHIN THE HONEST WALK RADIUS, which is the difference between
                // widening the CHOICE and widening the WANDER. Above Comfort every cell scores the
                // same, so these two bonuses are the entire decision in an empty field - and once the
                // filter reaches further than the avatar walks, they start handing that decision to
                // cells it will spend seconds crossing to. Measured: reaching two cells out made the
                // bot travel 14.4 world units a second instead of 8.4 and cost volcano 45 points,
                // in a field where 567 of 576 cells were already safe. A cell past the walk may still
                // win - but only by being genuinely CLEARER, never by being nicer.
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

                // The path check runs ONLY on a candidate that would otherwise win, which is what keeps
                // it near free: after the first few cells almost nothing improves on the incumbent.
                //
                // A DASH is exempt while it grants i-frames, and that exemption is the whole reason
                // the two discs answer differently here: crossing a lethal band is exactly what a dash
                // is for. Without i-frames it is not, and the dash obeys the same check as walking.
                if (straight <= dashReach && (cornered || DashInvulnerability > 0f || !blocked))
                {
                    var burst = new Candidate(true, point, clearance, score, FirstHit[index], straight);
                    if (burst.IsBetterThan(dash)) dash = burst;
                }

                // The route is cell-quantised and the avatar is not, so within one cell it cannot say
                // which of two neighbours is nearer. Taking the larger of the two keeps the detour
                // whenever there is one and the honest sub-cell distance whenever there is not; a walk
                // is never shorter than either.
                if (route <= ReachRadius && (cornered || !blocked))
                {
                    var step = new Candidate(true, point, clearance, score, FirstHit[index],
                        math.max(route, straight));
                    if (step.IsBetterThan(walk)) walk = step;
                }

                if (straight <= dashReach)
                {
                    var last = new Candidate(true, point, clearance, score, FirstHit[index], straight);
                    if (last.IsBetterThan(desperate)) desperate = last;
                }
            }

            // Walking first, then a dash, then the least bad place the bot cannot get to cleanly.
            var reachable = walk.Valid ? walk : dash.Valid ? dash : desperate;
            if (!reachable.Valid) return;

            // Reason one: the best place to stand cannot be walked to at all.
            //
            // ONLY WHILE NOTHING IS COMING. A reach dash is a convenience - it buys a better place to
            // stand - and it spends the same cooldown the escape dash needs to survive. volcano's
            // frame 6810 is what that costs: the bot dashed for reach at 6796, and when the thing
            // that killed it arrived eleven ticks later the cooldown had four ticks left to run. It
            // spent eleven of twenty-two dashes on reach in that run.
            //
            // So the luxury waits for a quiet moment, and "quiet" means what it means everywhere else
            // here: nothing is due to arrive at the cell the bot is standing in inside the horizon.
            var settledGround = avatarFirstHit == int.MaxValue;
            var dashForReach = CanDash && (settledGround || Recovering) && dash.Valid && walk.Valid
                               && dash.Distance > ReachRadius
                               && dash.Score > walk.Score + DashGainThreshold;

            // The second reason to dash, and the only one that needs the i-frames to exist at all:
            // something is about to hit the cell the bot is STANDING IN, soon enough that a dash's
            // invulnerability covers it.
            //
            // It used to ask about the DESTINATION, and that made it dead by construction rather than
            // merely rare - a corpus run of volcano spent 22 dashes and not one of them was this. The
            // comparison exists to prefer cells that are hit LATE, so the cell it hands back almost
            // never has an early FirstHit, and "the hit lands inside the window" was being asked of
            // the one cell selected for the hit landing as far away as possible. The same mistake as
            // section 9.13's stroll, in the same shape: a question about danger answered by looking
            // where the bot is going rather than where it is.
            //
            // With DashInvulnerability at 0 this is never true and the bot degrades to dashing for
            // reach and for time alone.
            // AT THE LAST MOMENT, NOT THE FIRST. The i-frames last a fixed time from the moment of
            // dashing, so spending them early covers an earlier window and leaves the real hit
            // uncovered - and the cooldown then keeps the bot from trying again. "Inside the window"
            // alone is true continuously in a dense pattern: volcano spent fifteen escape dashes that
            // way and was still on cooldown when the thing that killed it landed.
            //
            // One slot is the last tick at which a dash still arrives in time, so that is when it
            // goes. The window test stays as well, for the case where a slot is longer than the
            // invulnerability itself - slow playback, where one slot can be most of a second.
            var dashToAvoid = CanDash && DashInvulnerability > 0f
                                      && avatarFirstHit <= LastSlotToDash
                                      && avatarFirstHit * SecondsPerSlot <= DashInvulnerability;

            var chosen = dashForReach ? dash : reachable;

            // Reason two, and the one the first version was missing entirely: the target IS walkable,
            // just not in the time left. A dash is the difference between arriving and being hit on
            // the way - which is what a player spends it on far more often than on crossing a gap.
            // Asking only "can I reach it at all" made the bot hoard a cooldown it had every reason
            // to be spending.
            var secondsToImpact = SecondsToImpact(avatarFirstHit);
            var secondsToWalk = SecondsToCover(chosen.Distance);
            //
            // AND NOT FOR A GAP SHORTER THAN THE DASH ITSELF. The reason first written here was that
            // the burst is a fixed length and overshoots a near target - which is false: the dash
            // steers, so the bot rounds a near target rather than flying past it. The rule survives on
            // the true reason, which is the one thing a dash genuinely cannot do: it cannot STOP. It
            // arrives at a target three units away carrying dash speed and keeps carrying it for the
            // rest of dashTime, so the arrival taper - the whole mechanism that puts the bot ON a
            // target instead of through it - is disabled exactly where it was needed. volcano's frame
            // 6798 is that, and the hit is fourteen ticks later.
            var dashForTime = CanDash
                              && secondsToWalk > secondsToImpact * (Recovering ? 1f : DashUrgency)
                              && (Recovering || chosen.Distance >= DashTravel * 0.5f);

            var reason = ReflexDashReason.None;
            if (dashForReach) reason = ReflexDashReason.Reach;
            else if (dashToAvoid) reason = ReflexDashReason.Escape;
            else if (dashForTime) reason = ReflexDashReason.Time;

            var dashPressed = IsHorizonFull && reason != ReflexDashReason.None;


            // The refinement obeys the SAME reachability filter the argmax did. "Clearer nearby" is
            // very often the unreachable cell just past the edge of the disc, and weighting it would
            // quietly undo the filter - aiming the bot at the boundary of somewhere it cannot get to.
            // With unreachable neighbours excluded the result is a convex combination of points inside
            // a disc, so it is inside the disc by construction and needs no clamp afterwards.
            var reach = dashForReach ? math.max(DashRadius, ReachRadius) : ReachRadius;
            var target = chosen.Clearance >= Comfort
                ? chosen.Point
                : RefineTarget(chosen.Point, reach);

            // STEER ALONG THE ROUTE, NOT AT THE DESTINATION. The bot walks in straight lines, so
            // heading at a target the route bends around is heading into whatever it bends around.
            // The point taken is the one about a full step down the route, which is far enough not to
            // read as a staircase on a diagonal and near enough to actually follow a corner.
            // A dash is aimed straight at what it is dashing at; only walking follows a route.
            var steer = hasRoutes && !dashForReach
                ? RouteStep(chosen.Point, WalkRadius, target)
                : target;

            // The DISTANCE stays the route's, so the arrival taper still knows how far there is to go
            // even while the bot is aimed at an intermediate point close by.
            var toSteer = steer - AvatarPosition;
            var travel = chosen.Distance;
            var bearing = math.length(toSteer);
            var unit = bearing > math.EPSILON ? toSteer / bearing : float2.zero;

            // A DASH HAS TO GO SOMEWHERE, AND UNTIL NOW NOTHING ASKED WHERE. The cell that was chosen
            // supplies the BEARING only, and the field's opinion of that cell says nothing about the
            // point a dash-length along it. Measured on volcano: of eighteen hits in a run, the
            // repeated shape was a dash whose invulnerability expired with the bot still inside
            // something - it had crossed the danger it dashed away from and landed in the next one.
            //
            // WHAT THE PROBE POINT ACTUALLY IS, since the first version of this comment got it wrong
            // and the error is worth keeping visible: a dash is NOT a fixed burst the bot commits to.
            // AvatarController re-reads `direction` every frame of it, so the bot steers throughout
            // and loses only the ability to STOP. `AvatarPosition + unit * DashTravel` is therefore
            // not where it lands - it is where it would land if it held this bearing, i.e. the
            // furthest the commitment can carry it in the direction it is choosing right now. That is
            // still the right thing to ask about, because the part it cannot take back is the SPEED,
            // and re-measured on its own it is still worth having.
            //
            // The window is a MIN over the horizon, so this reads as "a bearing that stays safe",
            // which is the right question for a direction the bot picks up speed along and cannot
            // shed for a tenth of a second.
            //
            // Cornered used to WAIVE it outright, on the reasoning that with the bot's own ground
            // already lethal there is no safe landing to hold out for. Sound, and the conclusion was
            // still wrong: at dash speed a corridor narrower than the burst is crossed whole, so the
            // dash ends on the far side of whatever the corridor was between. Watched by the author:
            // a segment whose whole idea is standing still between two lasers, with room to do it,
            // and the bot dashing out of the gap and into one.
            //
            // So cornered RELAXES it instead. A dash out of somewhere lethal only has to aim somewhere
            // no worse than where it started, which keeps every crossing move the exemption existed
            // for and removes the one it never meant to allow.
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

            // NEVER STAND STILL INSIDE SOMETHING. The distance tie-break exists so the bot does not
            // cross the screen for an identical cell, and that reasoning holds only while the cell is
            // SAFE. Deep inside a collider the field saturates onto its own floor (-InfluenceRadius,
            // everywhere), so every reachable cell ties, the nearest one wins - and the nearest one is
            // the cell the bot is already standing in. It then lands inside the deadband and emits
            // nothing. Watched on weathergirl: sixty consecutive ticks at exactly one position, exactly
            // -4.40 of clearance, waiting to be killed.
            //
            // With no information in the field there is nothing to steer BY, so it steers by the drift
            // and re-samples somewhere else. Any motion is strictly better than none: standing still is
            // the one choice guaranteed not to leave.
            var escaping = cornered && travel <= Deadband
                                    && math.lengthsq(WanderDirection) > math.EPSILON;
            if (escaping)
            {
                unit = math.normalize(WanderDirection);
                target = AvatarPosition + unit * WalkRadius;
            }

            // A TARGET IT CANNOT STOP AT IS CIRCLED, NEVER BOUNCED BETWEEN. Lifting the turn limit
            // for the dash made the bot responsive and made this visible in the same run: volcano's
            // frame 7032, four consecutive ticks alternating between exactly two positions, the
            // direction flipping a full 180 degrees each one. Nothing was wrong with the target - the
            // bot was inside ArriveRadius of it, where the arrival taper would normally have slowed it
            // onto the spot. A dash has no taper (see the throttle below), so aiming AT a point closer
            // than one dash step guarantees an overshoot, and a sharp turn then aims straight back
            // through it.
            //
            // What a real player does with a dash they cannot cancel is go AROUND. Taking the tangent
            // to the current heading keeps the speed, keeps the bot near the point it wants, and
            // converges the moment the dash ends and the taper comes back. The side is chosen by
            // whichever perpendicular still points at the target, so it curves in rather than away.
            if (InDash && bearing > math.EPSILON && bearing < ArriveRadius
                       && math.lengthsq(Heading) > math.EPSILON)
            {
                var tangent = new float2(-Heading.y, Heading.x);
                if (math.dot(tangent, unit) < 0f) tangent = -tangent;

                unit = math.normalize(tangent);
            }

            // NOTHING TO STEER TOWARDS IS STILL NOT A REASON TO EMIT NOTHING. Sitting on the target
            // leaves `unit` at zero, and zero mid-dash is what hands the avatar back to its idle
            // angle - so the drift takes over, exactly as it does for a bot boxed inside a collider.
            if (InDash && math.lengthsq(unit) <= math.EPSILON
                       && math.lengthsq(WanderDirection) > math.EPSILON)
                unit = math.normalize(WanderDirection);

            // A DASH IS A COMMITMENT TO TRAVEL, and the mechanic has no way to express one in place:
            // AvatarController takes the direction as a THROTTLE as well, so a dash launched with a
            // tapered or empty vector covers a fraction of its designed distance - or, with no vector
            // at all, fires off along whatever idle angle the avatar happens to be facing. Both read
            // as the bot dashing uncontrollably while standing still, which is what it was doing.
            // A dash the bot is not going anywhere with is simply not taken.
            var wantsToTravel = escaping || (travel > Deadband && math.lengthsq(unit) > 0f);
            dashPressed &= wantsToTravel;

            // LENGTH IS MEANINGFUL. AvatarController integrates position += direction * moveSpeed * dt
            // without normalizing, so a short vector really is a slow step - which is how the bot
            // lands on a target instead of running through it and coming back. A device normalizes
            // because a stick has its own dead zone; the bot has no reason to.
            //
            // A dash is the one case that must NOT be tapered: it is a fixed-length burst, and
            // throttling it is the same as not dashing.
            // InDash keeps the taper off for the WHOLE dash rather than only its first tick: the
            // avatar cannot slow down anyway, so a tapered vector buys nothing and an empty one costs
            // the steering.
            var speed = dashPressed || escaping || InDash
                ? 1f
                : ReflexMath.ArrivalMagnitude(travel, ArriveRadius, Deadband);

            // Strolling rather than sprinting whenever there is nothing to run from. Without this the
            // wander turns every safe stretch into the bot crossing the screen at full speed for no
            // visible reason.
            //
            // "NOTHING TO RUN FROM" IS ABOUT WHERE THE BOT IS, NOT WHERE IT IS GOING, and asking only
            // the target made it amble away from live threats: watched on weathergirl leaving a cell
            // fifty milliseconds from lethal at 35% of its speed, because the roomy cell it was walking
            // towards cleared the comfort bar. A stroll is what the bot does when its own ground is
            // safe for the whole horizon; anything arriving cancels it.
            var settled = avatarFirstHit == int.MaxValue;
            if (!dashPressed && settled && chosen.Clearance >= Comfort)
                speed = math.min(speed, WanderSpeed);

            var direction = unit * speed;

            Result.Value = new ReflexDecision(true, target, direction, dashPressed,
                dashPressed ? reason : ReflexDashReason.None, chosen.Clearance, SlotCount,
                secondsToImpact, false, safeCells, bestAnywhere);
        }

        // Off the grid is NEUTRAL rather than clear or lethal: it is outside the camera, where the
        // avatar cannot stay anyway (the view clamp pulls it back) and where the edge term of the
        // window has already had its say. Answering "lethal" here would forbid every dash aimed near
        // the frame's border, which is most of them on a scroller.

        // The four-neighbourhood, not the eight: a diagonal neighbour touches only at a corner, and
        // counting it erodes a safe region by a cell and a half in the diagonals for no reason anyone
        // could point at. Cells off the grid are skipped rather than counted as anything - the border
        // is the camera's, and the edge term has already said what it thinks of that.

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

        // Off the grid is NEUTRAL rather than clear or lethal: it is outside the camera, where the
        // avatar cannot stay anyway (the view clamp pulls it back) and where the edge term of the
        // window has already had its say. Answering "lethal" here would forbid every dash aimed near
        // the frame's border, which is most of them on a scroller.

        // READ AT THE NEAREST CELL, AND INTERPOLATING WAS TRIED AND REVERTED. Bilinear reads plus a
        // sub-cell target search are more correct on their face - the field's whole content is
        // sub-cell distance and nearest-neighbour quantises it to 5.57 world units - and they measured
        // WORSE: volcano 4 -> 7 hits, weathergirl unchanged, over two versions of the refinement (a
        // discrete argmax, which also jittered, and a centroid over sub-cell samples, which did not).
        //
        // The reason is the one the resolution experiment already gave: what kills this bot is not
        // what it can see. Interpolation narrows an error the decisions were not losing to.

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

        // THE FIRST STEP OF A ROUTE, which is what the bot can actually act on. Walked backwards
        // from the destination through RouteFrom until the remaining distance is one step's worth -
        // so on a straight route it returns something close to the destination itself, and on a bent
        // one it returns the bend.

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

        // THE NEIGHBOURHOOD, NOT THE CELL. "Something is coming for me" is read off a sample taken at
        // a cell CENTRE, and on a wide camera that centre is up to four world units from the avatar -
        // ten times its own radius. A small object can therefore arrive on the bot without ever
        // touching the point the field asked about, and the bot is told it has four hundred
        // milliseconds when it has sixteen. volcano's frame 6807 is exactly that: an object called
        // `Hitbox`, alive for seven frames, appearing on top of an avatar whose own cell reported
        // nothing until it was already inside.
        //
        // Taking the earliest hit over the surrounding cells makes the ALARM conservative while
        // leaving the FIELD alone - and that distinction is the whole reason this is safe to do. Every
        // attempt to make the field itself pessimistic (inflating the avatar, flooring the comfort
        // bar, halving the cell) removed gaps the bot depends on threading and cost it most of the
        // level. This changes nothing about where the bot wants to go; it changes only how early it
        // treats its own ground as spent, which is what the escape dash and the stroll gate are for.

        /// <summary> The earliest slot at which anything lethal reaches the avatar's own neighbourhood.
        /// </summary>
        private int AvatarFirstHit()
        {
            var uv = ReflexMath.WorldToUv(AvatarPosition, CameraTransform);
            if (uv.x < 0f || uv.y < 0f || uv.x > 1f || uv.y > 1f) return int.MaxValue;

            var centre = ReflexMath.ClampCell(ReflexMath.UvToCell(uv, Resolution), Resolution);

            // ALL NINE, and the narrower version was measured rather than assumed: restricting it to
            // the quadrant the avatar stands in - the cells its body can actually overlap - reads as
            // the more careful choice and cost volcano eleven points of the level, 59.7% down to 48%.
            // The alarm is not trying to say where the avatar IS. It is trying to say that this
            // neighbourhood is about to stop being somewhere to stand, which is a question about the
            // region, and the region is what the ring of nine describes.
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

        // A cell centre is a quantized answer, and the quantum is a whole cell - so the target used to
        // JUMP by that much whenever the argmax moved next door, and the bot lurched with it. The
        // winner's own neighbourhood is a good enough local model of the field to interpolate inside:
        // a clearance-weighted centroid slides continuously as the field changes, which is what makes
        // the same decision read as a smooth course correction rather than as a twitch.

        // SKIPPED once the winner is comfortable, and that is not an optimization. Saturation makes
        // the top of the field a PLATEAU, so the best point in a comfortable neighbourhood is an
        // arbitrary one - and chasing it is the bot walking off a perfectly good spot for no gain,
        // which is the fidgeting the tolerance was added to stop. Refining is worth it exactly where
        // the field still has a slope: when the bot does not have enough room yet.

        // THE CANDIDATES ARE 576 CELL CENTRES AND THE AVATAR IS A CIRCLE OF RADIUS 0.4. Everything up
        // to here chooses between centres 5.57 world units apart, so the bot can ask to stand in a
        // REGION and never at a POINT - which is the whole of "it cannot hold a gap only it fits in".
        // This is where that is answered, and it had to stop being a centroid to answer it: a
        // clearance-weighted average of neighbouring centres lands inside the convex hull of the cells
        // it averaged, so it slides towards open space smoothly and can never sit BETWEEN two things.
        //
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