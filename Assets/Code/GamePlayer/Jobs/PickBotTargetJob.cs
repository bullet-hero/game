using BH.GamePlayer.Models.Bot;
using BH.GamePlayer.Utils;
using BH.Shared.Transforms;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace BH.GamePlayer.Jobs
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

#if BH_USE_BURST
    [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast, OptimizeFor =
 Unity.Burst.OptimizeFor.Performance)]
#endif
    public struct PickBotTargetJob : IJob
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
        [ReadOnly] public float DashRadius;
        [ReadOnly] public bool CanDash;

        /// <summary> Whether the horizon behind this decision is full. A dash is a blind commitment
        /// for its whole length, so it is never taken on a ring that is still refilling. Frozen
        /// counts as warm: the whole future is known, there is simply none of it. </summary>
        [ReadOnly] public bool IsWarm;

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

        /// <summary> How much of the time left the bot is willing to spend walking before it decides
        /// walking will not do. Below 1 so it commits with a margin rather than at the last frame. </summary>
        [ReadOnly] public float DashUrgency;

        /// <summary> How much real time one slot of the window covers, so a FirstHit index can be
        /// compared against the dash's invulnerability window. </summary>
        [ReadOnly] public float SecondsPerSlot;

        [ReadOnly] public float DashInvulnerability;

        [WriteOnly] public NativeReference<BotDecision> Result;

        public void Execute()
        {
            Result.Value = BotDecision.None;
            if (Collapsed.Length == 0 || !BotMath.IsUsableCamera(CameraTransform)) return;

            // The incumbent's bonus FADES with distance from where the bot was already going, rather
            // than applying to exactly one cell. A single-cell bonus does nothing about the case it
            // exists for: two neighbouring cells trading the argmax makes the target flicker across
            // their shared boundary, and the bonus sits on whichever one happens to hold it.
            var hasHold = HasPrevious && HoldRadius > 0f;
            var avatarFirstHit = AvatarFirstHit();

            // GROUND THE BOT CANNOT KEEP suspends the route's veto. Blocking exists to stop the bot
            // walking through something to reach somewhere better; it has nothing to say once staying
            // put is lethal too, and refusing every blocked destination would then pin it exactly
            // where it is being hit. The route's COST still shapes which way it goes - the cheapest
            // route is still the one crossing the fewest lethal cells - only the veto is lifted.
            //
            // Read off FirstHit rather than off the collapsed clearance, and that distinction is what
            // keeps a MOVING CAMERA out of it. FirstHit is written from the obstacle term alone - a
            // border sweeping over a cell is deliberately not a hit - whereas the clearance folds the
            // border in, so on any fast scroller the avatar's own cell scores negative and the bot
            // would declare itself cornered on every single frame.
            var cornered = avatarFirstHit != int.MaxValue;

            var walk = Candidate.None;
            var dash = Candidate.None;

            // The last resort, and the only one that ignores whether the way there is passable. When
            // every route out crosses something lethal - the bot is inside a pattern rather than
            // beside one - refusing all of them would leave it with no answer at all, and "which of
            // these gets hit LATEST" is exactly the comparison that still means something there.
            // Accumulated in the same pass, so it costs a struct rather than a second sweep.
            var desperate = Candidate.None;

            var dashReach = math.max(DashRadius, WalkRadius);
            var hasRoutes = RouteDistance.Length == Collapsed.Length;

            for (var index = 0; index < Collapsed.Length; index++)
            {
                var cellUv = BotMath.CellCentreUv(BotMath.CellOf(index, Resolution), Resolution);
                var point = BotMath.UvToWorld(cellUv, CameraTransform);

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
                var hold = hasHold
                    ? SwitchMargin * math.saturate(1f - math.distance(point, PreviousTarget) / HoldRadius)
                    : 0f;

                var distance = straight;

                // Both preferences apply to COMFORTABLE cells only, where the score has saturated and
                // every candidate ties anyway - so they decide between equals and never between a safe
                // cell and a dangerous one. The drift says which WAY to drift, the framing says where in
                // the frame to end up; they are separate because one is about time and one about place.
                var wander = 0f;
                var framing = 0f;
                if (clearance >= Comfort)
                {
                    framing = CameraBiasWeight * BotMath.CameraBias(cellUv, CameraSweetSpot);
                    if (distance > math.EPSILON)
                        wander = WanderWeight * math.dot((point - AvatarPosition) / distance,
                            WanderDirection);
                }

                var score = math.min(clearance, Comfort) + hold + wander + framing;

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
                if (route <= WalkRadius && (cornered || !blocked))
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
            var dashForReach = CanDash && dash.Valid && walk.Valid
                               && dash.Distance > WalkRadius
                               && dash.Score > walk.Score + DashGainThreshold;

            // The second reason to dash, and the only one that needs the i-frames to exist at all:
            // every reachable cell ends in a hit, and the hit lands inside the window a dash would
            // make the avatar untouchable for. With DashInvulnerability at 0 this is never true and
            // the bot degrades to dashing for reach alone.
            var dashToAvoid = CanDash && reachable.Clearance <= 0f
                                      && DashInvulnerability > 0f
                                      && reachable.FirstHit != int.MaxValue
                                      && reachable.FirstHit * SecondsPerSlot <= DashInvulnerability;

            var chosen = dashForReach ? dash : reachable;

            // Reason two, and the one the first version was missing entirely: the target IS walkable,
            // just not in the time left. A dash is the difference between arriving and being hit on
            // the way - which is what a player spends it on far more often than on crossing a gap.
            // Asking only "can I reach it at all" made the bot hoard a cooldown it had every reason
            // to be spending.
            var secondsToImpact = SecondsToImpact(avatarFirstHit);
            var secondsToWalk = SecondsToCover(chosen.Distance);
            var dashForTime = CanDash && secondsToWalk > secondsToImpact * DashUrgency;

            var reason = BotDashReason.None;
            if (dashForReach) reason = BotDashReason.Reach;
            else if (dashToAvoid) reason = BotDashReason.Escape;
            else if (dashForTime) reason = BotDashReason.Time;

            var dashPressed = IsWarm && reason != BotDashReason.None;


            // The refinement obeys the SAME reachability filter the argmax did. "Clearer nearby" is
            // very often the unreachable cell just past the edge of the disc, and weighting it would
            // quietly undo the filter - aiming the bot at the boundary of somewhere it cannot get to.
            // With unreachable neighbours excluded the result is a convex combination of points inside
            // a disc, so it is inside the disc by construction and needs no clamp afterwards.
            var reach = dashForReach ? math.max(DashRadius, WalkRadius) : WalkRadius;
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
            var speed = dashPressed || escaping
                ? 1f
                : BotMath.ArrivalMagnitude(travel, ArriveRadius, Deadband);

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

            Result.Value = new BotDecision(true, target, direction, dashPressed,
                dashPressed ? reason : BotDashReason.None, chosen.Clearance, SlotCount,
                secondsToImpact);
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

            var uv = BotMath.WorldToUv(destination, CameraTransform);
            if (uv.x < 0f || uv.y < 0f || uv.x > 1f || uv.y > 1f) return fallback;

            var index = BotMath.CellIndex(
                BotMath.ClampCell(BotMath.UvToCell(uv, Resolution), Resolution), Resolution);

            // Bounded by the cell count: RouteFrom is a tree rooted at the avatar, so it terminates,
            // and the guard is there because a corrupt array must not hang the frame.
            for (var guard = 0; guard < Collapsed.Length; guard++)
            {
                if (RouteDistance[index] <= lookahead) break;
                var previous = RouteFrom[index];
                if (previous < 0) break;
                index = previous;
            }

            return BotMath.UvToWorld(
                BotMath.CellCentreUv(BotMath.CellOf(index, Resolution), Resolution), CameraTransform);
        }

        /// <summary> Which slot the cell the avatar occupies first turns lethal on. </summary>
        private int AvatarFirstHit()
        {
            var uv = BotMath.WorldToUv(AvatarPosition, CameraTransform);
            if (uv.x < 0f || uv.y < 0f || uv.x > 1f || uv.y > 1f) return int.MaxValue;

            var cell = BotMath.ClampCell(BotMath.UvToCell(uv, Resolution), Resolution);
            return FirstHit[BotMath.CellIndex(cell, Resolution)];
        }

        // A cell centre is a quantized answer, and the quantum is a whole cell - so the target used to
        // JUMP by that much whenever the argmax moved next door, and the bot lurched with it. The
        // winner's own neighbourhood is a good enough local model of the field to interpolate inside:
        // a clearance-weighted centroid slides continuously as the field changes, which is what makes
        // the same decision read as a smooth course correction rather than as a twitch.

        // SKIPPED once the winner is comfortable, and that is not an optimization. Saturation makes
        // the top of the field a PLATEAU, so the centroid of a comfortable neighbourhood is its
        // middle - and chasing the middle of a plateau is the bot walking off a perfectly good spot
        // for no gain, which is the fidgeting the tolerance was added to stop. Interpolating is worth
        // it exactly where the field still has a slope: when the bot does not have enough room yet.

        /// <summary> The chosen cell's centre, pulled towards whichever of its REACHABLE neighbours
        /// are clearer. </summary>
        private float2 RefineTarget(float2 point, float reach)
        {
            var uv = BotMath.WorldToUv(point, CameraTransform);
            if (uv.x < 0f || uv.y < 0f || uv.x > 1f || uv.y > 1f) return point;

            var centre = BotMath.ClampCell(BotMath.UvToCell(uv, Resolution), Resolution);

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

            point = BotMath.UvToWorld(BotMath.CellCentreUv(cell, Resolution), CameraTransform);
            if (math.distancesq(point, AvatarPosition) > reachSq) return false;

            clearance = Collapsed[BotMath.CellIndex(cell, Resolution)];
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
                => !other.Valid || BotMath.IsBetter(Score, FirstHit, Distance,
                    other.Score, other.FirstHit, other.Distance);
        }
    }
}