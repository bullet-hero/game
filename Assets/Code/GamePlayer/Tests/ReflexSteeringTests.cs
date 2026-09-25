using BH.GamePlayer.Bots.Reflex;
using BH.GamePlayer.Bots.Reflex.Jobs;
using BH.GamePlayer.Bots.Reflex.Models;
using BH.GamePlayer.Jobs;
using BH.GamePlayer.Utils;
using BH.SDK.Transforms;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.GamePlayer.Tests
{
    // The choosing half of the bot, driven with hand-built grids so every rule can be asked about in
    // isolation. The job is run directly rather than scheduled - it is an IJob over a couple of
    // thousand cells, and a test that also has to reason about a JobHandle would be testing the job
    // system instead of the rule.
    //
    // The fixture is a 9x9 grid over an 18x18 camera at the origin, so one cell is exactly 2 world
    // units and cell (4,4) is the origin the avatar stands on. Every distance below is therefore a
    // whole number of cells, and a walk radius of 3 covers exactly the eight neighbours.

    /// <summary>
    /// <see cref="PickReflexTargetJob"/>: reachability, the tie-breaks, hysteresis, the deadband and both
    /// reasons to spend a dash.
    /// </summary>
    public class ReflexSteeringTests
    {
        private const int Size = 9;
        private const float CameraExtent = 18f;
        private const float CellWorldSize = CameraExtent / Size;

        private static readonly int2 Resolution = new(Size, Size);

        private static RectTransform2D Camera()
        {
            var camera = RectTransform2D.Default;
            camera.position = float2.zero;
            camera.size = new float2(CameraExtent, CameraExtent);
            camera.scale = new float2(1f, 1f);
            camera.pivot = new float2(0.5f, 0.5f);
            return camera;
        }

        /// <summary> World centre of a cell, which is what the job will report as a target. </summary>
        private static float2 CellPoint(int x, int y)
            => ReflexMath.UvToWorld(ReflexMath.CellCentreUv(new int2(x, y), Resolution), Camera());

        private static int Index(int x, int y) => ReflexMath.CellIndex(new int2(x, y), Resolution);

        private sealed class Grid
        {
            public NativeArray<float> Clearance;
            public NativeArray<int> FirstHit;

            public static Grid Uniform(float clearance, int firstHit = int.MaxValue)
            {
                var grid = new Grid
                {
                    Clearance = new NativeArray<float>(Size * Size, Allocator.Temp),
                    FirstHit = new NativeArray<int>(Size * Size, Allocator.Temp),
                };
                for (var i = 0; i < grid.Clearance.Length; i++)
                {
                    grid.Clearance[i] = clearance;
                    grid.FirstHit[i] = firstHit;
                }

                return grid;
            }

            public Grid Set(int x, int y, float clearance, int firstHit = int.MaxValue)
            {
                Clearance[Index(x, y)] = clearance;
                FirstHit[Index(x, y)] = firstHit;
                return this;
            }

            public void Dispose()
            {
                Clearance.Dispose();
                FirstHit.Dispose();
            }
        }

        private static ReflexDecision Decide(Grid grid, float walkRadius = 3f, float dashRadius = 3f,
            bool canDash = false, bool isHorizonFull = true, float2 avatar = default,
            float2 previousTarget = default, bool hasPrevious = false, float switchMargin = 0f,
            float comfort = float.MaxValue, float holdRadius = 0f, float deadband = 0f,
            float arriveRadius = 0f, float wanderSpeed = 1f, float2 wanderDirection = default,
            float wanderWeight = 0f, float cameraBiasWeight = 0f, float cameraSweetSpot = 0.5f,
            float dashGainThreshold = 0f, float horizonSeconds = 0.5f, float dashUrgency = 1f,
            float secondsPerSlot = 0.02f, float dashInvulnerability = 0f, int slotCount = 30,
            int alarmRadius = 0, float reachRadius = float.NaN, int erodeCells = 0,
            float dashTravel = 0f, bool recovering = false, bool inDash = false,
            bool dashLanding = true, float2 heading = default)
        {
            // The route wave runs for real, because it is what the reach filter and the "may I walk
            // there" question are made of now - a fixture that skipped it would be testing neither.
            var cells = Size * Size;
            var routeCost = new NativeArray<float>(cells, Allocator.Temp);
            var routeDistance = new NativeArray<float>(cells, Allocator.Temp);
            var routeFrom = new NativeArray<int>(cells, Allocator.Temp);
            var scratchCost = new NativeArray<float>(cells, Allocator.Temp);
            var scratchDistance = new NativeArray<float>(cells, Allocator.Temp);
            var scratchFrom = new NativeArray<int>(cells, Allocator.Temp);
            var heap = new NativeArray<int>(cells, Allocator.Temp);
            var heapIndex = new NativeArray<int>(cells, Allocator.Temp);

            var avatarCell = ReflexMath.ClampCell(
                ReflexMath.UvToCell(ReflexMath.WorldToUv(avatar, Camera()), Resolution), Resolution);

            // An empty grid has no cells to search; the job would index a resolution it does not have.
            if (grid.Clearance.Length == cells)
                new RouteClearanceGridJob
            {
                Collapsed = grid.Clearance,
                FirstHit = grid.FirstHit,
                Resolution = Resolution,
                CellSize = new float2(CellWorldSize, CellWorldSize),
                Origin = avatarCell,
                RouteCost = routeCost,
                RouteDistance = routeDistance,
                RouteFrom = routeFrom,
                Cost = scratchCost,
                Distance = scratchDistance,
                From = scratchFrom,
                Heap = heap,
                HeapIndex = heapIndex,
            }.Execute();

            var result = new NativeReference<ReflexDecision>(Allocator.Temp);
            try
            {
                new PickReflexTargetJob
                {
                    Collapsed = grid.Clearance,
                    FirstHit = grid.FirstHit,
                    RouteCost = routeCost,
                    RouteDistance = routeDistance,
                    RouteFrom = routeFrom,
                    AvatarCell = avatarCell,
                    CameraTransform = Camera(),
                    Resolution = Resolution,
                    SlotCount = slotCount,
                    AvatarPosition = avatar,
                    PreviousTarget = previousTarget,
                    HasPrevious = hasPrevious,
                    WalkRadius = walkRadius,
                    ReachRadius = float.IsNaN(reachRadius) ? walkRadius : reachRadius,
                    ErodeCells = erodeCells,
                    DashTravel = dashTravel,
                    Recovering = recovering,
                    InDash = inDash,
                    DashLanding = dashLanding,
                    Heading = heading,
                    DashRadius = dashRadius,
                    CanDash = canDash,
                    IsHorizonFull = isHorizonFull,
                    Comfort = comfort,
                    WanderDirection = wanderDirection,
                    WanderWeight = wanderWeight,
                    WanderSpeed = wanderSpeed,
                    CameraBiasWeight = cameraBiasWeight,
                    CameraSweetSpot = cameraSweetSpot,
                    SwitchMargin = switchMargin,
                    HoldRadius = holdRadius,
                    Deadband = deadband,
                    ArriveRadius = arriveRadius,
                    DashGainThreshold = dashGainThreshold,
                    HorizonSeconds = horizonSeconds,
                    DashUrgency = dashUrgency,
                    SecondsPerSlot = secondsPerSlot,
                    DashInvulnerability = dashInvulnerability,
                    AlarmRadius = alarmRadius,
                    Result = result,
                }.Execute();

                return result.Value;
            }
            finally
            {
                result.Dispose();
                routeCost.Dispose();
                routeDistance.Dispose();
                routeFrom.Dispose();
                scratchCost.Dispose();
                scratchDistance.Dispose();
                scratchFrom.Dispose();
                heap.Dispose();
                heapIndex.Dispose();
            }
        }

        // The target is a sub-cell point now (a clearance-weighted centroid of the winner's own
        // neighbourhood), so exact equality with a cell centre no longer holds - and that is the
        // point: a target that can only sit on cell centres jumps a whole cell at a time. What still
        // has to hold is WHICH cell it belongs to.
        private static void AssertTarget(ReflexDecision decision, int x, int y)
        {
            Assert.IsTrue(decision.Valid, "the bot must have decided something");

            var uv = ReflexMath.WorldToUv(decision.Target, Camera());
            var cell = ReflexMath.ClampCell(ReflexMath.UvToCell(uv, Resolution), Resolution);

            Assert.AreEqual(x, cell.x, "target cell x");
            Assert.AreEqual(y, cell.y, "target cell y");
        }

        /// <summary> The target is closer to one candidate than to the other - what a hysteresis case
        /// actually asserts once the target stopped being quantized. </summary>
        private static void AssertNearer(ReflexDecision decision, float2 expected, float2 other)
        {
            Assert.IsTrue(decision.Valid);
            Assert.Less(math.distance(decision.Target, expected),
                math.distance(decision.Target, other),
                $"target {decision.Target} should sit nearer {expected} than {other}");
        }

        #region Reachability

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_TakesTheMostClearCell_InsideTheWalkDisc()
        {
            var grid = Grid.Uniform(1f).Set(5, 4, 5f);
            try
            {
                AssertTarget(Decide(grid), 5, 4);
            }
            finally
            {
                grid.Dispose();
            }
        }

        /// <summary> A cell the avatar cannot get to inside the horizon is not a worse answer, it is
        /// not an answer - the filter is hard, and this is what makes the dash disc mean something. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_IgnoresABetterCell_OutsideTheWalkDisc()
        {
            // (6,4) is four world units away, past a walk radius of three.
            var grid = Grid.Uniform(1f).Set(6, 4, 99f).Set(5, 4, 5f);
            try
            {
                AssertTarget(Decide(grid), 5, 4);
            }
            finally
            {
                grid.Dispose();
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_EqualClearance_PrefersTheNearerCell()
        {
            // Both neighbours are equally clear; the avatar sits a little to the right of centre.
            var grid = Grid.Uniform(1f).Set(3, 4, 5f).Set(5, 4, 5f);
            try
            {
                AssertTarget(Decide(grid, avatar: new float2(0.5f, 0f)), 5, 4);
            }
            finally
            {
                grid.Dispose();
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_EmptyGrid_DecidesNothing()
        {
            var empty = new Grid
            {
                Clearance = new NativeArray<float>(0, Allocator.Temp),
                FirstHit = new NativeArray<int>(0, Allocator.Temp),
            };
            try
            {
                Assert.IsFalse(Decide(empty).Valid);
            }
            finally
            {
                empty.Dispose();
            }
        }

        #endregion

        #region Tolerance

        // The bot's goal saturates at COMFORT, not at the influence radius, and the difference is the
        // whole of "it will not settle down". Without it the goal is "as much room as possible": a
        // pocket the avatar fits in perfectly well still reads as bad, somewhere across the screen
        // reads as good, and the bot spends the level trying to migrate - oscillating on the boundary
        // wherever the migration is blocked. With it, anything roomy enough ties, and the tie-break
        // falls through to distance, which resolves to "stay where you are".

        /// <summary> Two cells that are both comfortable tie, so the nearer one wins - the bot keeps
        /// the small pocket it is already standing in rather than crossing the screen for a bigger
        /// one it does not need. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_ComfortableCells_Tie_SoItStaysWhereItIs()
        {
            // The cell under the avatar has just enough room; the one two units away has far more.
            var grid = Grid.Uniform(0.1f).Set(4, 4, 0.6f).Set(5, 4, 5f);
            try
            {
                AssertTarget(Decide(grid, comfort: 0.5f), 4, 4);
            }
            finally
            {
                grid.Dispose();
            }
        }

        /// <summary> Without the tolerance the same field drags it away, which is the behaviour this
        /// exists to remove. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_WithoutComfort_ChasesTheBiggerSpace()
        {
            var grid = Grid.Uniform(0.1f).Set(4, 4, 0.6f).Set(5, 4, 5f);
            try
            {
                AssertTarget(Decide(grid), 5, 4);
            }
            finally
            {
                grid.Dispose();
            }
        }

        /// <summary> Tolerance is not indifference: a cell that is genuinely too tight still loses to
        /// one that is merely adequate. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_BelowComfort_StillPrefersMoreRoom()
        {
            var grid = Grid.Uniform(0.05f).Set(5, 4, 0.4f);
            try
            {
                AssertTarget(Decide(grid, comfort: 0.5f), 5, 4);
            }
            finally
            {
                grid.Dispose();
            }
        }

        /// <summary> And a lethal cell is never comfortable, whatever the ceiling is. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_ComfortNeverExcusesAHit()
        {
            var grid = Grid.Uniform(-1f, 1).Set(5, 4, 0.6f);
            try
            {
                AssertTarget(Decide(grid, comfort: 0.5f), 5, 4);
            }
            finally
            {
                grid.Dispose();
            }
        }

        #endregion

        #region Damage minimisation

        /// <summary> Every reachable cell ends in a hit, so the one hit LATEST wins - even though it
        /// is the more crowded of the two by clearance alone. There is no separate mode for this. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_EverythingLethal_PrefersTheLatestHit()
        {
            var grid = Grid.Uniform(-5f, 1).Set(5, 4, -0.1f, 2).Set(3, 4, -4f, 20);
            try
            {
                AssertTarget(Decide(grid), 3, 4);
            }
            finally
            {
                grid.Dispose();
            }
        }

        /// <summary> With nothing lethal on the table the hit index says nothing and must not be
        /// allowed to outrank clearance. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_NothingLethal_IgnoresTheHitIndex()
        {
            var grid = Grid.Uniform(1f, 5).Set(5, 4, 5f, 1);
            try
            {
                AssertTarget(Decide(grid), 5, 4);
            }
            finally
            {
                grid.Dispose();
            }
        }

        #endregion

        #region Hysteresis and the deadband

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_ChallengerInsideTheMargin_KeepsThePreviousTarget()
        {
            var grid = Grid.Uniform(1f).Set(3, 4, 5f).Set(5, 4, 5.4f);
            try
            {
                var decision = Decide(grid, previousTarget: CellPoint(3, 4), hasPrevious: true,
                    switchMargin: 1f, holdRadius: 1f);
                AssertNearer(decision, CellPoint(3, 4), CellPoint(5, 4));
            }
            finally
            {
                grid.Dispose();
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_ChallengerBeyondTheMargin_MovesTheTarget()
        {
            var grid = Grid.Uniform(1f).Set(3, 4, 5f).Set(5, 4, 6.5f);
            try
            {
                var decision = Decide(grid, previousTarget: CellPoint(3, 4), hasPrevious: true,
                    switchMargin: 1f, holdRadius: 1f);
                AssertNearer(decision, CellPoint(5, 4), CellPoint(3, 4));
            }
            finally
            {
                grid.Dispose();
            }
        }

        /// <summary> The reported clearance is the cell's own, never the score the hysteresis bonus
        /// inflated - a caller reading it is asking about safety, not about the comparison. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_ReportsTheRealClearance_NotTheHysteresisScore()
        {
            var grid = Grid.Uniform(1f).Set(3, 4, 5f);
            try
            {
                var decision = Decide(grid, previousTarget: CellPoint(3, 4), hasPrevious: true,
                    switchMargin: 10f, holdRadius: 1f);
                Assert.AreEqual(5f, decision.Clearance, 0.001f);
            }
            finally
            {
                grid.Dispose();
            }
        }

        /// <summary> Standing on the target means asking for nothing. The twitch this prevents is never
        /// the position - it is the squish spring, the eye tween and the move trail restarting on every
        /// frame that claims movement, the same reason AvatarController has an arrival radius. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_SettledOnTheTarget_EmitsNoDirection()
        {
            var grid = Grid.Uniform(1f).Set(4, 4, 5f);
            try
            {
                var decision = Decide(grid, deadband: 0.5f);
                Assert.IsTrue(decision.Valid);
                Assert.AreEqual(0f, math.length(decision.Direction), 0.0001f);
            }
            finally
            {
                grid.Dispose();
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_AwayFromTheTarget_EmitsAUnitDirection()
        {
            var grid = Grid.Uniform(1f).Set(5, 4, 5f);
            try
            {
                var decision = Decide(grid, deadband: 0.5f);
                Assert.AreEqual(1f, math.length(decision.Direction), 0.001f,
                    "outside the arrive radius the bot asks for full speed");
                Assert.AreEqual(1f, decision.Direction.x, 0.001f);
            }
            finally
            {
                grid.Dispose();
            }
        }

        #endregion

        #region The straight line

        // The bot walks in straight lines and nothing else here knew that: it picked a point and
        // headed at it, so a point behind a collider was a point it walked into. That is why "go round
        // the side instead of straight through" used to work only when the direct line happened to be
        // clear. This is not pathfinding - it asks one question about one segment.

        /// <summary> A better cell behind a lethal band is not walked to; the flank is. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_WontWalkThroughALethalBand_AndTakesTheFlank()
        {
            // (6,4) is the best cell, but (5,4) between it and the avatar is lethal. (4,6) is a flank
            // that is merely good, with a clear line to it.
            var grid = Grid.Uniform(0.5f).Set(5, 4, -1f, 0).Set(6, 4, 9f).Set(4, 6, 3f);
            try
            {
                AssertTarget(Decide(grid, walkRadius: 5f, dashRadius: 5f), 4, 6);
            }
            finally
            {
                grid.Dispose();
            }
        }

        /// <summary> And there is no switching it off. The straight-line check it replaced was a
        /// sampled approximation with a sample count to tune; a route either passes through something
        /// or it does not, and the bot is never handed the version that walks into the band. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_TheRouteIsNotOptional()
        {
            var grid = Grid.Uniform(0.5f).Set(5, 4, -1f, 0).Set(6, 4, 9f).Set(4, 6, 3f);
            try
            {
                // The reach is generous enough to hold the flank AND the straight line, so the only
                // thing that can decide between them is what the way there costs.
                AssertTarget(Decide(grid, walkRadius: 5f, dashRadius: 5f), 4, 6);
            }
            finally
            {
                grid.Dispose();
            }
        }

        /// <summary> A DASH may cross a lethal band, because that is exactly what its i-frames are
        /// for - so the same field resolves the other way once a dash is available. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_ADashMayCrossWhatWalkingMayNot()
        {
            // The band sits TWO cells out, clear of the avatar's own neighbourhood, so that this is
            // about reach and nothing else. Adjacent, it would set the alarm off - AvatarFirstHit
            // reads the neighbourhood now - and the reach dash would rightly stand down to keep the
            // cooldown for surviving, which is a different rule with its own test.
            var grid = Grid.Uniform(0.5f).Set(6, 4, -1f, 0).Set(8, 4, 9f);
            try
            {
                var decision = Decide(grid, walkRadius: 3f, dashRadius: 9f, canDash: true, dashInvulnerability: 0.2f, dashGainThreshold: 1f);

                AssertTarget(decision, 8, 4);
                Assert.IsTrue(decision.DashPressed);
            }
            finally
            {
                grid.Dispose();
            }
        }

        /// <summary> Already inside something suspends the check: every way out starts lethal, and
        /// refusing all of them would pin the bot where it is dying. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_Cornered_IgnoresThePathCheck()
        {
            var grid = Grid.Uniform(-1f, 0).Set(6, 4, 5f);
            try
            {
                AssertTarget(Decide(grid, walkRadius: 5f, dashRadius: 5f), 6, 4);
            }
            finally
            {
                grid.Dispose();
            }
        }

        #endregion

        #region Wandering

        /// <summary> Among cells the comparison has already called equally comfortable, the drift
        /// decides - which is what stops a settled bot from standing perfectly still. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_BreaksComfortableTies_TowardsTheDrift()
        {
            var grid = Grid.Uniform(5f);
            try
            {
                var right = Decide(grid, comfort: 0.5f, wanderWeight: 0.1f,
                    wanderDirection: new float2(1f, 0f));
                var left = Decide(grid, comfort: 0.5f, wanderWeight: 0.1f,
                    wanderDirection: new float2(-1f, 0f));

                Assert.Greater(right.Target.x, 0f, "it should drift the way it is pointed");
                Assert.Less(left.Target.x, 0f);
            }
            finally
            {
                grid.Dispose();
            }
        }

        /// <summary> And it may never outweigh real clearance - a tight cell in the drift direction
        /// still loses to a comfortable one away from it. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_TheDriftNeverOutweighsClearance()
        {
            var grid = Grid.Uniform(0.05f).Set(3, 4, 5f);
            try
            {
                var decision = Decide(grid, comfort: 0.5f, wanderWeight: 0.1f,
                    wanderDirection: new float2(1f, 0f));

                AssertTarget(decision, 3, 4);
            }
            finally
            {
                grid.Dispose();
            }
        }

        /// <summary> Strolling, not sprinting: with nothing to run from the emitted speed is capped. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_WhileOnlyWandering_MovesAtTheStrollingSpeed()
        {
            var grid = Grid.Uniform(5f).Set(5, 4, 5.1f);
            try
            {
                // A drift is what makes a settled bot move at all - without one the comfortable
                // cells tie and the nearest, which is the one it stands on, wins.
                var decision = Decide(grid, comfort: 0.5f, wanderSpeed: 0.35f, wanderWeight: 0.1f,
                    wanderDirection: new float2(1f, 0f));

                Assert.AreEqual(0.35f, math.length(decision.Direction), 0.001f);
            }
            finally
            {
                grid.Dispose();
            }
        }

        // A STROLL IS ABOUT WHERE THE BOT STANDS, NOT WHERE IT IS GOING. Asking only the target made
        // it amble away from live threats - watched on weathergirl leaving a cell fifty milliseconds
        // from lethal at 35% of its speed, because the roomy cell it was walking towards cleared the
        // comfort bar all by itself.

        /// <summary> Anything arriving at the cell the bot occupies cancels the stroll, however roomy
        /// the place it is heading for. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_WithSomethingArrivingUnderneath_DoesNotStroll()
        {
            // Roomy everywhere, but the avatar's own cell turns lethal three slots out - and a cell
            // with a FirstHit always carries a clearance BELOW zero, since Forgive only ever scales a
            // lethal cell towards zero. A grid claiming otherwise is not one the collapse can produce.
            var grid = Grid.Uniform(5f).Set(4, 4, -0.5f, 3);
            try
            {
                var decision = Decide(grid, comfort: 0.5f, wanderSpeed: 0.35f);
                Assert.AreEqual(1f, math.length(decision.Direction), 0.001f,
                    "a bot with something coming may not walk away at a third of its speed");
            }
            finally
            {
                grid.Dispose();
            }
        }

        /// <summary> But a cell that is NOT comfortable is not a stroll, and gets full speed. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_WhenItIsNotComfortable_MovesAtFullSpeed()
        {
            var grid = Grid.Uniform(0.05f).Set(5, 4, 0.2f);
            try
            {
                var decision = Decide(grid, comfort: 0.5f, wanderSpeed: 0.35f);
                Assert.AreEqual(1f, math.length(decision.Direction), 0.001f);
            }
            finally
            {
                grid.Dispose();
            }
        }

        #endregion

        #region The camera

        // Two halves of one decision, and only the second is a taste. Leaving the frame is a
        // CONSTRAINT - the avatar is clamped back in every frame, so a point outside it is somewhere
        // it cannot be - and it reaches this job already folded into the collapsed clearance. What
        // this job owns is the preference: where in the frame to idle once nothing is pushing.

        /// <summary> With the bias off, an even field settles the bot dead centre - which is the
        /// behaviour the author asked to be rid of. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_WithoutTheCameraBias_SettlesInTheMiddleOfTheFrame()
        {
            var grid = Grid.Uniform(5f);
            try
            {
                var decision = Decide(grid, walkRadius: 9f, dashRadius: 9f, comfort: 0.5f);
                Assert.Less(math.length(decision.Target), CellWorldSize,
                    "an even field with no preference ties on distance, i.e. on standing still");
            }
            finally
            {
                grid.Dispose();
            }
        }

        /// <summary> With it on, the same field moves the bot off the centre - roughly a quarter of
        /// the frame out, which is where the default sweet spot sits. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_WithTheCameraBias_LeavesTheMiddleOfTheFrame()
        {
            var grid = Grid.Uniform(5f);
            try
            {
                var decision = Decide(grid, walkRadius: 9f, dashRadius: 9f, comfort: 0.5f,
                    cameraBiasWeight: 0.1f);

                var offset = math.length(decision.Target);
                Assert.Greater(offset, CameraExtent * 0.15f, "it should not settle in the middle");
                Assert.Less(offset, CameraExtent * 0.4f, "nor hug the border it is meant to dislike");
            }
            finally
            {
                grid.Dispose();
            }
        }

        /// <summary> And like the drift, it may never outweigh real clearance: a tight cell at the
        /// sweet spot still loses to a comfortable one dead centre. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_TheCameraBiasNeverOutweighsClearance()
        {
            var grid = Grid.Uniform(0.4f).Set(4, 4, 5f);
            try
            {
                AssertTarget(Decide(grid, walkRadius: 9f, dashRadius: 9f, comfort: 0.5f,
                    cameraBiasWeight: 0.5f), 4, 4);
            }
            finally
            {
                grid.Dispose();
            }
        }

        // A CELL THE BORDER IS ABOUT TO SWEEP IS NOT A CELL THE BOT IS INSIDE. Both read as negative
        // clearance, and telling them apart is what FirstHit is for - it is written from the obstacle
        // term alone. Conflating them cost the bot its path check on every fast scroller, and then -
        // once the path check learned to read the clearance directly - cost it its answer entirely,
        // because the sample nearest the avatar is the avatar's own cell.

        /// <summary> A camera-negative cell under the avatar does not suspend the path check: the bot
        /// still refuses the lethal band and takes the flank. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_StandingWhereTheBorderWillSweep_KeepsThePathCheck()
        {
            var grid = Grid.Uniform(0.5f)
                .Set(4, 4, -1f)
                .Set(5, 4, -1f, 0)
                .Set(6, 4, 9f)
                .Set(4, 6, 3f);
            try
            {
                AssertTarget(Decide(grid, walkRadius: 5f, dashRadius: 5f), 4, 6);
            }
            finally
            {
                grid.Dispose();
            }
        }

        /// <summary> And it still answers at all, which is the failure the discrimination exists to
        /// prevent: every path starts in the avatar's own cell. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_WholeFrameLeavingTheCamera_StillDecidesSomething()
        {
            var grid = Grid.Uniform(-2f).Set(6, 4, -0.5f);
            try
            {
                var decision = Decide(grid, walkRadius: 5f, dashRadius: 5f);

                Assert.IsTrue(decision.Valid, "a camera outrunning the bot may not mute it");
                AssertTarget(decision, 6, 4);
            }
            finally
            {
                grid.Dispose();
            }
        }

        /// <summary> Being genuinely inside a collider still does suspend it - that exemption is the
        /// one this narrowing had to keep. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_StandingInsideACollider_StillSuspendsThePathCheck()
        {
            var grid = Grid.Uniform(0.5f)
                .Set(4, 4, -1f, 0)
                .Set(5, 4, -1f, 0)
                .Set(6, 4, 9f)
                .Set(4, 6, 3f);
            try
            {
                // Eight, not five: the clean way round the band is 5.7 units long, so a five-unit
                // reach would be refusing the far cell for being FAR rather than for being blocked,
                // and the test would pass for the wrong reason.
                AssertTarget(Decide(grid, walkRadius: 8f, dashRadius: 8f), 6, 4);
            }
            finally
            {
                grid.Dispose();
            }
        }

        #endregion

        // A REACH DASH IS A LUXURY AND SPENDS THE SAME COOLDOWN SURVIVAL NEEDS. volcano's frame 6810
        // is what that costs: the bot dashed to reach a better cell, and eleven ticks later the thing
        // that killed it arrived with four ticks of cooldown still to run.

        /// <summary> With something due at the bot's own ground, the reach dash stands down. The
        /// alarm is passed explicitly because "own ground" is a NEIGHBOURHOOD whose width is a
        /// setting, and this fixture puts the threat one cell over. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_WithSomethingDue_DoesNotSpendTheDashOnReach()
        {
            var grid = Grid.Uniform(0.5f).Set(6, 4, -1f, 0).Set(8, 4, 9f).Set(4, 5, -1f, 3);
            try
            {
                var decision = Decide(grid, walkRadius: 3f, dashRadius: 9f, canDash: true,
                    dashInvulnerability: 0f, dashGainThreshold: 1f, alarmRadius: 1);

                Assert.AreNotEqual(ReflexDashReason.Reach, decision.DashReason,
                    "the cooldown is owed to whatever is arriving, not to a better view");
            }
            finally
            {
                grid.Dispose();
            }
        }

        /// <summary> The escape dash asks about the bot's own ground, not its destination: the
        /// comparison hands back cells chosen for being hit LATE, so asking them was asking the one
        /// question guaranteed to answer no. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_EscapeDash_AsksAboutTheGroundTheBotIsOn()
        {
            var grid = Grid.Uniform(5f).Set(4, 4, -1f, 1);
            try
            {
                var decision = Decide(grid, canDash: true, secondsPerSlot: 0.02f, dashInvulnerability: 0.2f, deadband: 0.05f);

                Assert.IsTrue(decision.DashPressed);
                Assert.AreEqual(ReflexDashReason.Escape, decision.DashReason);
            }
            finally
            {
                grid.Dispose();
            }
        }

        #region Steering through a dash

        // A DASH IS A SPEED BOOST YOU CAN STEER, NOT A LUNGE YOU COMMIT TO - AvatarController's dash
        // branch takes `direction` every frame and only falls back to the idle angle when there is no
        // input at all. Two rules follow, and the bot was breaking both: it must keep emitting a
        // direction for the whole dash, and it must turn at once rather than through the response
        // time, which at dash speed is about nine world units spent mid-turn.

        /// <summary> Sitting on the target mid-dash still emits a full vector: an empty one hands the
        /// avatar back to its idle angle, which is the "flying dumbly forward" that was watched. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_MidDash_NeverEmitsAnEmptyVector()
        {
            // Uniform and comfortable, so the winner is the avatar's own cell and the taper would
            // otherwise collapse the vector inside the deadband.
            var grid = Grid.Uniform(5f);
            try
            {
                var settled = Decide(grid, comfort: 1f, deadband: 0.05f, arriveRadius: 1.2f);
                var dashing = Decide(grid, comfort: 1f, deadband: 0.05f, arriveRadius: 1.2f,
                    wanderDirection: new float2(1f, 0f), inDash: true);

                Assert.Less(math.length(settled.Direction), 1f,
                    "standing on the target is exactly when the taper should bite");
                Assert.AreEqual(1f, math.length(dashing.Direction), 0.001f,
                    "but never while the avatar cannot stop anyway");
            }
            finally
            {
                grid.Dispose();
            }
        }

        // AND THE LAUNCH TICK IS THE OTHER HALF OF THAT, WHICH WENT UNTESTED FOR LONGER. Mid-dash an
        // empty vector merely hands the avatar its idle angle; ON the tick the dash starts it costs
        // the dash itself. The bot drives in direction mode, and AvatarMovement refuses a dash with
        // no direction outright (DocsPublic/en/docs/1_game/6_avatar.md, "The dash"), so the press does not fail -
        // it evaporates, after the diagnostics have counted it. The two answers must therefore agree:
        // either there is a vector, or there is no press.

        /// <summary> Boxed in with no drift to escape by, the bot emits nothing AND presses nothing -
        /// a dash it cannot aim is refused here rather than silently inside the avatar. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_DashLaunch_NeverPressesWithoutAVector()
        {
            // Uniformly lethal and hit on the very next slot: every cell ties, so the nearest one
            // wins and the nearest one is the cell the avatar is standing on. That is exactly the
            // state in which the escape reason is true and there is nowhere to carry it.
            var grid = Grid.Uniform(-1f, 1);
            try
            {
                var stuck = Decide(grid, canDash: true, secondsPerSlot: 0.02f,
                    dashInvulnerability: 0.2f);

                Assert.AreEqual(0f, math.length(stuck.Direction), 0.001f,
                    "nothing to steer by and no drift to fall back on");
                Assert.IsFalse(stuck.DashPressed,
                    "so the press must not survive the vector it would have travelled along");
                Assert.AreEqual(ReflexDashReason.None, stuck.DashReason);

                // The same frame with a drift to spend: now there IS somewhere to go, and the dash is
                // allowed to ride it.
                var escaping = Decide(grid, canDash: true, secondsPerSlot: 0.02f,
                    dashInvulnerability: 0.2f, wanderDirection: new float2(1f, 0f));

                Assert.Greater(math.length(escaping.Direction), 0f);
            }
            finally
            {
                grid.Dispose();
            }
        }

        // THE INVARIANT ITSELF, ASKED OF THE TYPE RATHER THAN OF THE JOB. PickReflexTargetJob's
        // `wantsToTravel` is one construction site of a decision; ReflexLookahead.Deflect is another,
        // and it returns the decision untouched when the heading is empty. Stating the rule in the
        // constructor is what makes every site obey it.

        /// <summary> A decision carrying no direction never carries a dash press either, whoever built
        /// it and whatever reason it was given. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Decision_DashWithNoHeading_IsNotPressedAtAll()
        {
            var empty = new ReflexDecision(true, float2.zero, float2.zero, true,
                ReflexDashReason.Escape, 1f, 30, 0.1f);

            Assert.IsFalse(empty.DashPressed);
            Assert.AreEqual(ReflexDashReason.None, empty.DashReason,
                "a reason for a dash that was not taken is a diagnostic that lies");

            var moving = new ReflexDecision(true, float2.zero, new float2(1f, 0f), true,
                ReflexDashReason.Escape, 1f, 30, 0.1f);

            Assert.IsTrue(moving.DashPressed);
            Assert.AreEqual(ReflexDashReason.Escape, moving.DashReason);

            Assert.IsFalse(moving.Deflect(float2.zero).DashPressed,
                "and the narrowphase cannot deflect a press onto nothing either");
        }

        // A DASH CANNOT STOP, SO A TARGET INSIDE THE TAPER IS A TARGET IT WILL OVERSHOOT. Aiming at
        // one and turning sharply produces a two-cycle: over and back, over and back, 180 degrees
        // every tick - watched on volcano's frame 7032 the moment the turn limit came off. Circling
        // is what a player does with a dash they cannot cancel, and it converges by itself the tick
        // the dash ends.

        /// <summary> Mid-dash and already on top of the target, the bot turns across it rather than
        /// straight at it. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_MidDash_CirclesATargetItCannotStopAt()
        {
            // Uniform, so the winner is the avatar's own cell (4,4), whose centre is the origin.
            // The avatar sits 0.6 units along +x INSIDE that cell, so the bearing is small, real, and
            // points straight back down the heading - which is the two-cycle exactly.
            var grid = Grid.Uniform(5f);
            try
            {
                var heading = new float2(1f, 0f);
                var decision = Decide(grid, avatar: new float2(0.6f, 0f), comfort: 1f,
                    deadband: 0.001f, arriveRadius: 1.2f, wanderDirection: new float2(1f, 0f),
                    inDash: true, heading: heading);

                Assert.AreEqual(1f, math.length(decision.Direction), 0.001f,
                    "a dash still emits a full vector");
                Assert.Less(math.abs(math.dot(decision.Direction, heading)), 0.5f,
                    "and it goes ACROSS the heading rather than back down it");
            }
            finally
            {
                grid.Dispose();
            }
        }

        /// <summary> Far from the target the rule does not apply: there is room to arrive, so the
        /// bot aims at it. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_MidDash_StillAimsAtATargetItHasRoomToReach()
        {
            // The one clear cell is four cells out, i.e. eight world units - far outside the taper,
            // so the rule above must not touch it. The walk radius is widened to reach it at all.
            var grid = Grid.Uniform(1f);
            grid.Set(Size - 1, Size / 2, 9f);
            try
            {
                // No comfort cap here on purpose: saturating at 1 would tie the far cell with every
                // other one and hand the win to the nearest, which is the avatar's own.
                var decision = Decide(grid, walkRadius: 9f, arriveRadius: 1.2f,
                    wanderDirection: new float2(1f, 0f), inDash: true,
                    heading: new float2(0f, 1f));

                // The avatar defaults to the origin, so the bearing IS the target.
                Assert.AreEqual(CellPoint(Size - 1, Size / 2), decision.Target,
                    "the fixture is only meaningful if the far cell actually won");
                Assert.Greater(math.dot(math.normalize(decision.Direction),
                    math.normalize(decision.Target)), 0.7f,
                    "a target a whole grid away is arrived at, not circled");
            }
            finally
            {
                grid.Dispose();
            }
        }

        #endregion

        #region The grace window after a hit

        // AvatarRules.DamageTimeout means the next collision after a hit costs no life for about a
        // second, and the knockback has just put the bot somewhere it did not choose. So for that
        // window the dash is not braver, it is CHEAPER: the urgency test stops discounting and a dash
        // no longer has to be worth half its own travel. Watched by the author - the bot took a hit,
        // walked out of the same hazard too slowly, and took the next one.

        /// <summary> A short hop the bot would normally refuse - not worth half a dash - is taken
        /// while it is recovering. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_Recovering_SpendsTheDashOnAShortEscape()
        {
            // Walking there is too slow on BOTH ticks - that half of the test is deliberately not the
            // discriminator. What differs is only whether a dash has to be worth half its own travel:
            // the target is eight units out and the burst is thirty.
            var grid = Grid.Uniform(-4f, 0).Set(4, 4, -1f, 1).Set(8, 4, 5f);
            try
            {
                var settled = Decide(grid, walkRadius: 9f, canDash: true, dashTravel: 30f,
                    secondsPerSlot: 0.05f, dashUrgency: 0.75f, deadband: 0.05f);
                var hurt = Decide(grid, walkRadius: 9f, canDash: true, dashTravel: 30f,
                    secondsPerSlot: 0.05f, dashUrgency: 0.75f, deadband: 0.05f, recovering: true);

                Assert.AreNotEqual(ReflexDashReason.Time, settled.DashReason,
                    "thirty units of burst is not how you cross eight, on an ordinary tick");
                Assert.AreEqual(ReflexDashReason.Time, hurt.DashReason,
                    "but it is while the game is not charging for the mistake");
            }
            finally
            {
                grid.Dispose();
            }
        }

        /// <summary> The window is a setting and switching it off restores the ordinary behaviour -
        /// nothing about recovery is baked into the comparison. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_NotRecovering_KeepsTheOrdinaryDashRules()
        {
            var grid = Grid.Uniform(-4f, 0).Set(4, 4, -1f, 1).Set(8, 4, 5f);
            try
            {
                var decision = Decide(grid, walkRadius: 9f, canDash: true, dashTravel: 30f,
                    secondsPerSlot: 0.05f, dashUrgency: 0.75f, deadband: 0.05f, recovering: false);

                Assert.AreNotEqual(ReflexDashReason.Time, decision.DashReason);
            }
            finally
            {
                grid.Dispose();
            }
        }

        #endregion

        #region Manoeuvring where a dash does not fit

        // A DASH IS THE ONE MOVE THE BOT CANNOT MAKE SMALL - a fixed burst of dashSpeed * dashTime -
        // so in a corridor narrower than that burst it necessarily ends on the far side of whatever
        // the corridor was between. `cornered` used to WAIVE the landing check outright, which handed
        // out that permission in exactly the place it must not be given.

        /// <summary> Cornered and boxed in: the only landing a dash can reach is lethal, and standing
        /// still is no worse, so the dash is not taken. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_CorneredInAGap_DoesNotDashIntoTheWall()
        {
            // The bot's own cell is mildly lethal; everything a dash could reach is far worse.
            var grid = Grid.Uniform(-4f, 0).Set(4, 4, -0.2f, 3);
            try
            {
                var decision = Decide(grid, canDash: true, dashRadius: 9f, dashTravel: 6f,
                    dashInvulnerability: 0.2f, secondsPerSlot: 0.02f);

                Assert.AreNotEqual(ReflexDashReason.Escape, decision.DashReason,
                    "a burst that cannot fit in the gap is not an escape from it");
            }
            finally
            {
                grid.Dispose();
            }
        }

        /// <summary> But a dash that crosses INTO better ground is exactly what the exemption is for,
        /// and it survives. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_CorneredWithSomewhereToLand_StillDashes()
        {
            // The room sits SIX units out, which is exactly one dash - the landing is what the check
            // reads, so room the burst stops short of or flies past would prove nothing. The reach is
            // wide enough for that cell to be the one chosen, since a dash only ever borrows the
            // bearing of whatever the argmax picked.
            var grid = Grid.Uniform(-4f, 0).Set(4, 4, -0.2f, 1).Set(7, 4, 5f);
            try
            {
                var decision = Decide(grid, walkRadius: 7f, canDash: true, dashRadius: 9f,
                    dashTravel: 6f, dashInvulnerability: 0.2f, secondsPerSlot: 0.02f,
                    deadband: 0.05f);

                Assert.IsTrue(decision.DashPressed,
                    "crossing a lethal band towards room is the whole reason i-frames exist");
            }
            finally
            {
                grid.Dispose();
            }
        }

        #endregion

        #region Standing in the room rather than against its wall

        // ABOVE Comfort EVERY CELL TIES, so among cells safe for the whole window only distance
        // decides - and the nearest safe cell is the one pressed against the danger. The bot lived on
        // the boundary of whatever room it had, which is exactly the shape of the hits left on both
        // corpus levels: it knows, it runs, and it is a cell short.

        /// <summary> With erosion off, the winner is simply the nearest safe cell - the one touching
        /// the lethal one. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_WithoutErosion_SettlesAgainstTheDanger()
        {
            var grid = Grid.Uniform(5f).Set(5, 4, -1f, 0);
            try
            {
                // The avatar's own cell (4, 4) touches the lethal one and is the nearest of the ties.
                AssertTarget(Decide(grid, comfort: 1f, erodeCells: 0), 4, 4);
            }
            finally
            {
                grid.Dispose();
            }
        }

        /// <summary> With erosion on, the same field moves it off the boundary: a cell whose
        /// neighbour is lethal is no longer comfortable, however clear it is itself. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_WithErosion_StepsOffTheBoundary()
        {
            var grid = Grid.Uniform(5f).Set(5, 4, -1f, 0);
            try
            {
                // Comfort low enough that a clear cell IS comfortable, so the winner is taken as it
                // stands rather than blended with its neighbours by RefineTarget.
                var decision = Decide(grid, comfort: 1f, erodeCells: 1);
                var uv = ReflexMath.WorldToUv(decision.Target, Camera());
                var cell = ReflexMath.ClampCell(ReflexMath.UvToCell(uv, Resolution), Resolution);

                Assert.IsTrue(decision.Valid);

                // Off the boundary, not necessarily along any particular axis: stepping to (4, 3) is
                // as good an answer as (3, 4), and which one wins is the index order of two cells that
                // tie. What must not survive is the avatar's own cell, which touches the lethal one.
                Assert.IsFalse(cell.x == 4 && cell.y == 4,
                    "the cell touching the lethal one is not where the bot should settle");
                Assert.IsFalse(cell.x == 5 && cell.y == 4, "and least of all the lethal one itself");
            }
            finally
            {
                grid.Dispose();
            }
        }

        /// <summary> It changes where in the room the bot stands and nothing else: the clearance it
        /// reports is still the cell's own, so every verdict read off a failure stays honest. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_Erosion_DoesNotRewriteTheReportedClearance()
        {
            var grid = Grid.Uniform(5f).Set(5, 4, -1f, 0);
            try
            {
                Assert.AreEqual(5f, Decide(grid, comfort: 1f, erodeCells: 1).Clearance, 0.001f);
            }
            finally
            {
                grid.Dispose();
            }
        }

        #endregion

        #region Being inside something

        // THE FIELD SATURATES, AND DEEP INSIDE A COLLIDER THAT MAKES IT FLAT. DecodeClearance floors at
        // -InfluenceRadius, so every cell in a large enough shape reports the same number - which means
        // every cell TIES, the distance tie-break decides, and the nearest cell is the one the bot is
        // already standing in. It then lands in its own deadband and emits nothing at all.
        //
        // Sixty consecutive ticks of that were watched on weathergirl before something arrived and
        // killed it. Standing still is the one choice guaranteed not to leave.

        /// <summary> Inside a collider with a flat field, the bot moves anyway - by the drift, at full
        /// speed, because there is nothing left to steer by. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_InsideAFlatLethalField_MovesByTheDriftInsteadOfFreezing()
        {
            var grid = Grid.Uniform(-4.4f, 0);
            try
            {
                var decision = Decide(grid, deadband: 0.05f,
                    wanderDirection: new float2(1f, 0f));

                Assert.AreEqual(1f, math.length(decision.Direction), 0.001f,
                    "a bot inside a collider may not emit a zero vector");
                Assert.Greater(decision.Direction.x, 0.9f, "and it should leave the way it is drifting");
            }
            finally
            {
                grid.Dispose();
            }
        }

        /// <summary> With a real way out, the drift is not consulted - the field still decides. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_InsideACollider_WithSomewhereBetter_GoesThereNotWithTheDrift()
        {
            var grid = Grid.Uniform(-4.4f, 0).Set(4, 6, -1f, 0);
            try
            {
                // Reachable on purpose: at the default walk radius that cell is two cells away and
                // the disc does not hold it, which is the escape firing correctly rather than a
                // better cell being ignored.
                var decision = Decide(grid, walkRadius: 5f, dashRadius: 5f, deadband: 0.05f,
                    wanderDirection: new float2(1f, 0f));

                AssertTarget(decision, 4, 6);
                Assert.Greater(decision.Direction.y, 0.5f, "it should be heading at the better cell");
            }
            finally
            {
                grid.Dispose();
            }
        }

        /// <summary> And the escape is for being INSIDE something, not for being settled: a bot standing
        /// on a safe cell still stands still, which is the whole of the deadband. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_SettledOnASafeCell_StillStandsStill()
        {
            var grid = Grid.Uniform(5f);
            try
            {
                var decision = Decide(grid, deadband: 0.05f,
                    wanderDirection: new float2(1f, 0f));

                Assert.AreEqual(0f, math.length(decision.Direction), 0.001f);
            }
            finally
            {
                grid.Dispose();
            }
        }

        /// <summary> A flat field the bot is NOT inside is not an emergency either - it is simply an
        /// empty stretch of level. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_FlatButNotLethal_DoesNotTriggerTheEscape()
        {
            var grid = Grid.Uniform(-1f);
            try
            {
                var decision = Decide(grid, deadband: 0.05f,
                    wanderDirection: new float2(1f, 0f));

                Assert.AreEqual(0f, math.length(decision.Direction), 0.001f,
                    "negative from the camera border is not being inside a collider");
            }
            finally
            {
                grid.Dispose();
            }
        }

        #endregion

        #region Dashing

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_DashesForReach_WhenTheGainClearsTheThreshold()
        {
            var grid = Grid.Uniform(1f).Set(6, 4, 20f).Set(5, 4, 2f);
            try
            {
                var decision = Decide(grid, dashRadius: 6f, canDash: true, dashGainThreshold: 1f);
                AssertTarget(decision, 6, 4);
                Assert.IsTrue(decision.DashPressed);
            }
            finally
            {
                grid.Dispose();
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_DoesNotDashForReach_WhenTheGainIsTooSmall()
        {
            var grid = Grid.Uniform(1f).Set(6, 4, 2.5f).Set(5, 4, 2f);
            try
            {
                var decision = Decide(grid, dashRadius: 6f, canDash: true, dashGainThreshold: 1f);
                AssertTarget(decision, 5, 4);
                Assert.IsFalse(decision.DashPressed);
            }
            finally
            {
                grid.Dispose();
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_NeverDashes_WithoutTheCooldown()
        {
            var grid = Grid.Uniform(1f).Set(6, 4, 20f);
            try
            {
                Assert.IsFalse(Decide(grid, dashRadius: 6f, canDash: false, dashGainThreshold: 1f)
                    .DashPressed);
            }
            finally
            {
                grid.Dispose();
            }
        }

        // The reason a good player spends a dash MOST of the time, and the one the first version could
        // not express at all: the target is perfectly walkable, just not before the hit lands. Asking
        // only "can I reach it" made the bot hoard a cooldown it had every reason to be spending.

        /// <summary> Walking there takes longer than the time left, so the dash buys TIME rather than
        /// distance - and the target is inside walking range the whole while. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_DashesForTime_WhenWalkingWouldNotArriveBeforeTheHit()
        {
            // The avatar's own cell turns lethal at slot 2, i.e. in 0.04s; walking the two units to
            // (5,4) costs a third of a 0.5s horizon over a walk radius of 3, i.e. ~0.33s.
            var grid = Grid.Uniform(-1f, 2).Set(5, 4, 5f);
            try
            {
                var decision = Decide(grid, canDash: true, secondsPerSlot: 0.02f);

                AssertTarget(decision, 5, 4);
                Assert.IsTrue(decision.DashPressed);
                Assert.AreEqual(ReflexDashReason.Time, decision.DashReason);
                Assert.AreEqual(0.04f, decision.SecondsToImpact, 0.001f);
            }
            finally
            {
                grid.Dispose();
            }
        }

        /// <summary> With plenty of time it walks, and keeps the dash. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_DoesNotDashForTime_WhenWalkingArrivesInTime()
        {
            // Nothing lethal anywhere, so there is no clock to beat.
            var grid = Grid.Uniform(1f).Set(5, 4, 5f);
            try
            {
                var decision = Decide(grid, canDash: true);

                Assert.IsFalse(decision.DashPressed);
                Assert.AreEqual(ReflexDashReason.None, decision.DashReason);
                Assert.IsTrue(float.IsPositiveInfinity(decision.SecondsToImpact));
            }
            finally
            {
                grid.Dispose();
            }
        }

        /// <summary> Urgency is the margin it commits with: the same situation dashes sooner the lower
        /// the fraction of the remaining time it is willing to spend walking. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_DashUrgency_DecidesHowEarlyItCommits()
        {
            // Walking to (5,4) costs ~0.33s; the hit lands at slot 20, i.e. 0.40s away.
            var grid = Grid.Uniform(-1f, 20).Set(5, 4, 5f);
            try
            {
                Assert.IsFalse(Decide(grid, canDash: true, dashUrgency: 1f).DashPressed,
                    "0.33s of walking fits inside 0.40s when it is willing to spend all of it");
                Assert.IsTrue(Decide(grid, canDash: true, dashUrgency: 0.5f).DashPressed,
                    "it does not fit inside half of it");
            }
            finally
            {
                grid.Dispose();
            }
        }

        /// <summary> Cornered, and the hit lands inside the window a dash makes the avatar untouchable
        /// for - so the dash is worth spending even though it reaches nowhere better. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_DashesToAvoid_WhenTheHitLandsInsideTheInvulnerability()
        {
            // Somewhere to go, because a dash is a commitment to TRAVEL - see the travel gate. Every
            // cell is lethal, but one is less lethal and two units away.
            var grid = Grid.Uniform(-2f, 1).Set(5, 4, -0.5f, 1);
            try
            {
                var decision = Decide(grid, canDash: true, secondsPerSlot: 0.02f,
                    dashInvulnerability: 0.2f);
                Assert.IsTrue(decision.DashPressed);
            }
            finally
            {
                grid.Dispose();
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_DoesNotDashToAvoid_WhenTheHitLandsAfterTheInvulnerability()
        {
            var grid = Grid.Uniform(-1f, 25);
            try
            {
                var decision = Decide(grid, canDash: true, secondsPerSlot: 0.02f,
                    dashInvulnerability: 0.2f);
                Assert.IsFalse(decision.DashPressed);
            }
            finally
            {
                grid.Dispose();
            }
        }

        /// <summary> With i-frames switched off entirely (a level authored against solid obstacles),
        /// the escape dash must not exist at all - only the reach one. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_NoInvulnerability_NeverDashesToAvoid()
        {
            var grid = Grid.Uniform(-1f, 0);
            try
            {
                Assert.IsFalse(Decide(grid, canDash: true, dashInvulnerability: 0f).DashPressed);
            }
            finally
            {
                grid.Dispose();
            }
        }

        // AND IT DOES NOT AIM WHERE ONLY A DASH COULD GET IT EITHER. This test used to assert the
        // opposite - that the cold ring still targeted the far cell - and that was pinning a defect:
        // the reach dash had no IsHorizonFull term, so the bot picked a destination BEYOND its
        // walking reach, chosen precisely because a dash could cover it, and then declined to dash
        // and walked there at full speed across whatever the dash was meant to cross. The gate was
        // on the button alone, which made the header true of the press and false of the plan.

        /// <summary> A dash is a blind commitment for its whole length, so it is never taken on a ring
        /// that is still refilling - and neither is the destination that only a dash could reach.
        /// This is what makes a scrub in the editor safe. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_ColdRing_NeitherDashesNorAimsWhereOnlyADashReaches()
        {
            var grid = Grid.Uniform(1f).Set(6, 4, 20f);
            try
            {
                var decision = Decide(grid, dashRadius: 6f, canDash: true, isHorizonFull: false,
                    dashGainThreshold: 1f);

                Assert.IsFalse(decision.DashPressed, "a cold horizon may steer, but not commit");
                Assert.AreNotEqual(CellPoint(6, 4), decision.Target,
                    "nor may it walk towards a cell it chose because a dash could reach it");
            }
            finally
            {
                grid.Dispose();
            }
        }

        #endregion

        #region Frozen

        // A paused level is the frozen mode, not a degenerate one: the head slot is the only slot
        // there is, the whole future is known because there is none of it, and the bot is expected to
        // play WELL. The caller says so by handing IsHorizonFull true with a single slot - the regression a
        // naive "ValidSlots >= RingSlots" would introduce is that the bot stops dashing on pause
        // forever.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_Frozen_StillDashes()
        {
            var grid = Grid.Uniform(1f).Set(6, 4, 20f);
            try
            {
                var decision = Decide(grid, dashRadius: 6f, canDash: true, isHorizonFull: true,
                    dashGainThreshold: 1f, slotCount: 1);
                Assert.IsTrue(decision.DashPressed);
                Assert.AreEqual(1, decision.Slots);
            }
            finally
            {
                grid.Dispose();
            }
        }

        /// <summary> On a paused level the bot walks to the safest cell and then stands there. It must
        /// not keep asking for a direction once it has arrived. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pick_Frozen_SettlesAndStandsStill()
        {
            var grid = Grid.Uniform(1f).Set(5, 4, 5f);
            try
            {
                var target = CellPoint(5, 4);
                var arrived = Decide(grid, avatar: target, previousTarget: target, hasPrevious: true,
                    deadband: 0.5f, slotCount: 1);

                AssertTarget(arrived, 5, 4);
                Assert.AreEqual(0f, math.length(arrived.Direction), 0.0001f);
            }
            finally
            {
                grid.Dispose();
            }
        }

        #endregion
    }
}