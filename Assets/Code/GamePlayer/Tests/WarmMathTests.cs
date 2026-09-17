using BH.GamePlayer.Bots.Reflex;
using BH.GamePlayer.Bots.Warm;
using Unity.Mathematics;
using NUnit.Framework;
using BH.SDK.Avatars;
using BH.SDK.Rules;

namespace BH.GamePlayer.Tests
{
    // THE ARITHMETIC THAT DECIDES HOW STRONG THE WARM BOT'S PROMISE IS. Two of these are load bearing
    // in a way a reader would not guess from the signatures:
    //
    //   ResolveStride is a CEILING the level gives way to, not a preference. If it ever returned a
    //   stride the level does not fit in, the bake allocates past its own budget and a phone dies
    //   inside a level load - so the property under test is the inequality, not a particular number.
    //
    //   CellCost is where "zero damage is the objective, not a preference" stops being a sentence and
    //   becomes a comparison. One hit has to outweigh a whole level of discomfort, or a plan quietly
    //   trades the promise for a roomier route.

    /// <summary> <see cref="WarmMath"/> - the warm bot's own pure math. </summary>
    [TestFixture]
    public class WarmMathTests
    {
        private const float Tolerance = 1e-4f;

        /// <summary> 64x36, the shipped grid. </summary>
        private const int Cells = 64 * 36;

        #region Slots

        // Frames are given as OFFSETS from the timeline's first frame - F puts one on the
        // timeline - which is the space the bot's slot lattice is anchored in.
        private static int F(int offset) => FrameRules.MinFrame + offset;


        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SlotCount_RoundsUp_SoTheLastFramesAreStillPlanned()
        {
            Assert.AreEqual(5, WarmMath.SlotCount(10, 2));
            Assert.AreEqual(4, WarmMath.SlotCount(10, 3));
            Assert.AreEqual(1, WarmMath.SlotCount(1, 3));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SlotCount_EmptyLevel_IsNothingToPlan()
        {
            Assert.AreEqual(0, WarmMath.SlotCount(0, 2));
            Assert.AreEqual(0, WarmMath.SlotCount(-5, 2));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SlotAndFrame_RoundTrip()
        {
            for (var slot = 0; slot < 8; slot++)
            {
                var frame = WarmMath.SlotToFrame(slot, 3);
                Assert.AreEqual(slot, WarmMath.FrameToSlot(frame, 3));
            }
        }

        // A frame BETWEEN two slots belongs to the one already in force - the plan says where to be at
        // the ends of a slot, and everything inside it is still travelling towards the later end.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FrameToSlot_RoundsDown()
        {
            // The lattice is anchored on the timeline's first frame, so a frame is measured as how
            // far past it the frame sits.
            Assert.AreEqual(0, WarmMath.FrameToSlot(F(2), 3));
            Assert.AreEqual(1, WarmMath.FrameToSlot(F(3), 3));
            Assert.AreEqual(1, WarmMath.FrameToSlot(F(5), 3));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FrameToSlot_BeforeTheLevel_IsTheFirstSlot()
            => Assert.AreEqual(0, WarmMath.FrameToSlot(-40, 3));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SlotSeconds_IsStrideOverFramerate()
            => Assert.AreEqual(2f / 60f, WarmMath.SlotSeconds(2, 60), Tolerance);

        #endregion

        #region Memory

        // THE PROPERTY, NOT THE NUMBER. What matters is that whatever comes back, the bake it
        // describes fits the budget it was given - a test pinning a particular stride would have to be
        // rewritten the day the grid resolution moves, and would stop guarding anything.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ResolveStride_WhateverItReturns_TheBakeFitsTheBudget()
        {
            foreach (var frames in new[] { 600, 3600, 10800, 36000 })
            foreach (var budgetMb in new[] { 16, 48, 192, 1024 })
            {
                var stride = WarmMath.ResolveStride(frames, Cells, 1, budgetMb);
                var bytes = WarmMath.BakeBytes(WarmMath.SlotCount(frames, stride), Cells);

                Assert.LessOrEqual(bytes, (long)budgetMb * 1024L * 1024L,
                    $"{frames} frames at {budgetMb} MB resolved to stride {stride}");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ResolveStride_ThatFits_KeepsWhatTheAuthorAsked()
            => Assert.AreEqual(4, WarmMath.ResolveStride(600, Cells, 4, 1024));

        // It may only ever RAISE. Lowering it would spend memory the author did not offer, and would
        // silently make a bake on a small level cost more than the same bake on a large one.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ResolveStride_NeverGoesBelowTheAuthoredOne()
        {
            for (var preferred = 1; preferred <= 8; preferred++)
                Assert.GreaterOrEqual(WarmMath.ResolveStride(10800, Cells, preferred, 1024), preferred);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ResolveStride_AnImpossibleBudget_StopsAtTheCoarsestPlan()
            => Assert.AreEqual(WarmMath.MaxResolvedStride,
                WarmMath.ResolveStride(int.MaxValue / 2, Cells, 1, 16));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveStride_NothingToPlan_KeepsTheAuthoredStride()
            => Assert.AreEqual(3, WarmMath.ResolveStride(0, Cells, 3, 16));

        #endregion

        #region Cost

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CellCost_Comfortable_CostsNothing()
            => Assert.AreEqual(0f, WarmMath.CellCost(9f, 9f, 4f, 1000f), Tolerance);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CellCost_Tight_CostsTheDeficit()
            => Assert.AreEqual(3f, WarmMath.CellCost(1f, 1f, 4f, 1000f), Tolerance);

        // ONLY A COLLIDER IS A HIT. The camera border cannot damage the avatar - it is clamped back
        // inside the frame every frame - so a cell squeezed by the border alone is uncomfortable and
        // nothing more. Conflating the two makes every level with a moving camera read as unplannable.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CellCost_SqueezedByTheBorderAlone_IsNotAHit()
        {
            var cost = WarmMath.CellCost(5f, -2f, 4f, 1000f);

            Assert.IsFalse(WarmMath.IsHit(cost, 1000f));
            Assert.Greater(cost, 0f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CellCost_InsideACollider_IsAHit()
        {
            var cost = WarmMath.CellCost(-0.5f, -0.5f, 4f, 1000f);
            Assert.IsTrue(WarmMath.IsHit(cost, 1000f));
        }

        // Depth breaks ties among lethal cells, so a route that must cross a collider clips its edge
        // rather than sitting in its middle.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CellCost_DeeperInside_CostsMore()
            => Assert.Greater(WarmMath.CellCost(-5f, -5f, 4f, 1000f),
                WarmMath.CellCost(-0.1f, -0.1f, 4f, 1000f));

        // THE WHOLE PROMISE, AS ONE COMPARISON. However uncomfortable a clean route is, and for
        // however long, it must still beat a route that is hit once.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CellCost_OneHit_OutweighsAWholeLevelOfDiscomfort()
        {
            const float comfort = 4f;
            const float penalty = 100000f;

            // The worst a comfortable-but-tight cell can cost is the whole comfort radius, and a
            // three-minute level at stride 2 is about 5400 of them.
            var worstCleanLevel = comfort * 5400f;
            var oneHit = WarmMath.CellCost(0f, 0f, comfort, penalty);

            Assert.Greater(oneHit, worstCleanLevel);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void PredictedHits_CountsWholePenalties()
        {
            Assert.AreEqual(0, WarmMath.PredictedHits(999f, 1000f));
            Assert.AreEqual(1, WarmMath.PredictedHits(1000f, 1000f));
            Assert.AreEqual(3, WarmMath.PredictedHits(3400f, 1000f));
        }

        #endregion

        #region Stride and the frozen bot

        // THE DEFECT THESE EXIST FOR, and it was invisible from the code: the layer transition can
        // only step to a cell the avatar could actually reach inside one slot, so if the walk covers
        // less than one cell the ONLY reachable cell is the one it stands in. The plan is then
        // perfectly correct and produces a route of identical waypoints, all level - which on screen
        // reads as the bot standing still rather than as a bug, and did.
        //
        // The numbers are not marginal. Levels here play on cameras tens of units across, so a
        // 64-cell grid on weathergirl's 107-unit frame has cells of 1.67 while a two-frame slot at a
        // move speed of 10 covers 0.33. Five times short, and worse the wider the camera.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void StrideForCell_IsAlwaysEnoughToCrossACellDiagonal()
        {
            foreach (var cameraWidth in new[] { 16f, 20f, 40f, 107f, 200f })
            foreach (var walkSpeed in new[] { 4f, 10f, 25f })
            {
                var camera = new float2(cameraWidth, cameraWidth * 9f / 16f);
                var cellSize = WarmMath.CellSize(camera, new int2(64, 36));

                var stride = WarmMath.StrideForCell(cellSize, walkSpeed, 60);
                var reach = WarmMath.WalkReach(walkSpeed, WarmMath.SlotSeconds(stride, 60));

                Assert.GreaterOrEqual(reach, math.length(cellSize) - Tolerance,
                    $"camera {cameraWidth} at speed {walkSpeed} resolved to stride {stride}, " +
                    "which cannot reach a neighbouring cell - the plan would stand still");
            }
        }

        // The regression in one line: whatever ResolveStride returns, the avatar can move on it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ResolveStride_NeverLeavesThePlanUnableToMove()
        {
            var camera = new float2(107f, 60f);
            var cellSize = WarmMath.CellSize(camera, new int2(64, 36));
            var geometry = WarmMath.StrideForCell(cellSize, 10f, 60);

            foreach (var frames in new[] { 600, 3600, 10800 })
            foreach (var preferred in new[] { 1, 2, 8 })
            {
                var stride = WarmMath.ResolveStride(frames, Cells, preferred, 1024, geometry);
                var reach = WarmMath.WalkReach(10f, WarmMath.SlotSeconds(stride, 60));

                Assert.GreaterOrEqual(reach, math.length(cellSize) - Tolerance);
            }
        }

        // A memory cap may only ever make a slot LONGER, so it can never undo the geometry floor.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ResolveStride_TheGeometryFloorSurvivesTheMemoryCap()
        {
            var tight = WarmMath.ResolveStride(10800, Cells, 1, 16, 11);
            var loose = WarmMath.ResolveStride(10800, Cells, 1, 1024, 11);

            Assert.GreaterOrEqual(loose, 11);
            Assert.GreaterOrEqual(tight, loose);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void StrideForCell_AStandingAvatar_DoesNotDivideByZero()
        {
            Assert.AreEqual(1, WarmMath.StrideForCell(new float2(1f, 1f), 0f, 60));
            Assert.AreEqual(1, WarmMath.StrideForCell(new float2(1f, 1f), 10f, 0));
        }

        #endregion

        #region Sub-cell sampling

        // WHAT THIS PINS IS THE READING THE COARSE GRID THROWS AWAY. The plan samples cell CENTRES and
        // inflates the avatar by half a cell diagonal so a centre may stand for its whole cell; on a
        // 178-unit camera that was an effective radius of 2.17 against the 0.2 hitbox measured beside
        // it, so every gap under about four units reads as solid. The grid is a distance field, so interpolating
        // between its samples recovers the corridor - and the lattice the interpolation runs on is
        // the CENTRES, offset half a cell from the cell grid, which is the easy thing to get wrong.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SampleCoord_AtACellCentre_LandsExactlyOnThatCell()
        {
            var resolution = new int2(8, 4);
            WarmMath.SampleCoord(ReflexMath.CellCentreUv(new int2(3, 2), resolution), resolution,
                out var cell, out var t);

            Assert.AreEqual(new int2(3, 2), cell);
            Assert.AreEqual(0f, t.x, 1e-5f);
            Assert.AreEqual(0f, t.y, 1e-5f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SampleCoord_HalfwayBetweenTwoCentres_SplitsThemEvenly()
        {
            var resolution = new int2(8, 4);
            var a = ReflexMath.CellCentreUv(new int2(3, 2), resolution);
            var b = ReflexMath.CellCentreUv(new int2(4, 2), resolution);

            WarmMath.SampleCoord((a + b) * 0.5f, resolution, out var cell, out var t);

            Assert.AreEqual(new int2(3, 2), cell);
            Assert.AreEqual(0.5f, t.x, 1e-4f);
            Assert.AreEqual(0f, t.y, 1e-4f);
        }

        // Outside the lattice on the near edge the base cell is -1, which is legal: the caller clamps
        // when it fetches. What must NOT happen is the blend weight wrapping.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SampleCoord_OutsideTheLattice_KeepsTheWeightInRange()
        {
            var resolution = new int2(8, 4);

            for (var i = 0; i <= 20; i++)
            {
                var uv = new float2(i / 20f, i / 20f);
                WarmMath.SampleCoord(uv, resolution, out _, out var t);

                Assert.GreaterOrEqual(t.x, 0f);
                Assert.LessOrEqual(t.x, 1f);
                Assert.GreaterOrEqual(t.y, 0f);
                Assert.LessOrEqual(t.y, 1f);
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Bilinear_AtTheCorners_ReturnsTheCorners()
        {
            Assert.AreEqual(1f, WarmMath.Bilinear(1f, 2f, 3f, 4f, new float2(0f, 0f)), 1e-5f);
            Assert.AreEqual(2f, WarmMath.Bilinear(1f, 2f, 3f, 4f, new float2(1f, 0f)), 1e-5f);
            Assert.AreEqual(3f, WarmMath.Bilinear(1f, 2f, 3f, 4f, new float2(0f, 1f)), 1e-5f);
            Assert.AreEqual(4f, WarmMath.Bilinear(1f, 2f, 3f, 4f, new float2(1f, 1f)), 1e-5f);
        }

        // THE CORRIDOR CASE, which is the whole reason this exists: two lethal centres with room
        // between them read as a ridge rather than as a wall.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Bilinear_BetweenTwoLowSamples_ReadsHigherThanEither()
        {
            const float low = 0.1f;
            const float high = 2f;

            var middle = WarmMath.Bilinear(low, high, low, high, new float2(0.5f, 0.5f));

            Assert.Greater(middle, low);
        }

        #endregion

        #region The dash window

        // THE HALF OF THE DASH THE PLAN NEVER USED. Reach was modelled from the start; the i-frames -
        // which are what makes a hard place crossable at all - were not, so the bot went through whole
        // corpus levels without dashing once. The window is counted in WHOLE slots after the launch,
        // because a dash starts somewhere inside its own slot and claiming that partial one would let
        // the plan walk into something on protection that had already lapsed.
        //
        // AND IT IS THE WINDOW OF ONE DASH, NOT OF THE CONSTANT. A dash scaled to the distance it was
        // asked for scales its i-frames with it, so the planner passes the constant times the fraction
        // it planned - which is the whole reason this takes the time as a parameter.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void InvulnerableSlots_ShippedNumbersOnVolcano_CoverTwoSlots()
            => Assert.AreEqual(2,
                WarmMath.InvulnerableSlots(AvatarRules.DashInvulnerabilityTime, 8f / 60f));

        // The shortest dash there is, on the same stride: AvatarRules.MinDashFraction of the window
        // - one world unit of reach, so about a seventh of it - which does not cover a whole slot at
        // all. A planner claiming the full one here crosses a lethal slot on protection that lapsed
        // inside the launch slot.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void InvulnerableSlots_ShortestDash_CoversNothingOnThatStride()
            => Assert.AreEqual(0, WarmMath.InvulnerableSlots(
                AvatarRules.DashInvulnerabilityTime * AvatarRules.MinDashFraction, 8f / 60f));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void InvulnerableSlots_FinerStride_CoversMore()
            => Assert.AreEqual(4, WarmMath.InvulnerableSlots(0.2f, 0.05f));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void InvulnerableSlots_RoundsDownAndNeverBelowZero()
        {
            Assert.AreEqual(0, WarmMath.InvulnerableSlots(0.1f, 0.133f));
            Assert.AreEqual(0, WarmMath.InvulnerableSlots(0f, 0.133f));
            Assert.AreEqual(0, WarmMath.InvulnerableSlots(0.2f, 0f));
        }

        // Rounded the other way, and for the opposite reason: a route that assumed a dash the
        // cooldown would swallow walks into what it meant to cross.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CooldownSlots_RoundsUp()
        {
            Assert.AreEqual(2, WarmMath.CooldownSlots(0.25f, 8f / 60f));
            Assert.AreEqual(int.MaxValue, WarmMath.CooldownSlots(0.25f, 0f));
        }

        // AN EXACT FIT COSTS A WHOLE EXTRA SLOT, and that is the answer changing rather than the
        // rounding being sloppy. A dash is released by the cooldown AND by a frame having been
        // sampled while touchable since the last one, so the earliest legal dash is one verified
        // frame PAST the cooldown - a plan landing exactly on the boundary asks for a dash the
        // verifier swallows.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CooldownSlots_ClearsAnExactBoundaryRatherThanLandingOnIt()
        {
            Assert.AreEqual(2, WarmMath.CooldownSlots(0.133f, 0.133f));
            Assert.AreEqual(3, WarmMath.CooldownSlots(0.4f, 0.2f));
        }

        #endregion

        #region Repair widening

        // THE BEHAVIOUR THIS PINS IS THE ANSWER TO A REAL STALL. A window that kept re-planning the
        // same few slots in front of an unavoidable wall produced the same route every attempt, and
        // the loading screen sat at one percentage while it did so. Each attempt now reaches a whole
        // RepairSlotsBefore further back - which is what makes it a different question - and the
        // reach is bounded so one stubborn hit cannot re-plan an ever larger prefix of the level.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void RepairAnchor_FirstAttempt_IsOneStepBack()
            => Assert.AreEqual(940, WarmMath.RepairAnchor(1000, 0, 60, 0));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RepairAnchor_EachAttempt_ReachesStrictlyFurtherBack()
        {
            var floor = WarmMath.RepairFloor(1000, 60, 2048, 8);
            var previous = int.MaxValue;

            for (var attempt = 0; attempt < 8; attempt++)
            {
                var anchor = WarmMath.RepairAnchor(1000, attempt, 60, floor);

                Assert.Less(anchor, previous, $"attempt {attempt} did not reach further back");
                previous = anchor;
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RepairAnchor_NeverReachesPastTheFloor()
        {
            const int passes = 3;
            var floor = WarmMath.RepairFloor(1000, 60, 2048, passes);

            for (var attempt = 0; attempt < 32; attempt++)
                Assert.GreaterOrEqual(WarmMath.RepairAnchor(1000, attempt, 60, floor), floor);
        }

        // The whole point of the ceiling: one hit may not re-plan an unbounded prefix of the level.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void RepairFloor_IsCappedByTheAuthorsCeiling()
            => Assert.AreEqual(1000 - 240, WarmMath.RepairFloor(1000, 60, 240, 8));

        // And no deeper than the last attempt will actually reach, or every snapshot pays for range
        // nothing uses.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void RepairFloor_IsNoDeeperThanTheLastAttemptNeeds()
            => Assert.AreEqual(1000 - 180, WarmMath.RepairFloor(1000, 60, 2048, 3));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void RepairFloor_NearTheStartOfTheLevel_StopsAtZero()
        {
            Assert.AreEqual(0, WarmMath.RepairFloor(20, 60, 2048, 3));
            Assert.AreEqual(0, WarmMath.RepairAnchor(20, 0, 60, 0));
        }

        #endregion

        #region Sweep sub-sampling

        // WHAT THIS PINS IS THE DIFFERENCE BETWEEN A SNAPSHOT AND AN INTERVAL. A slot spans several
        // frames and a bullet crosses a cell inside one of them; sampled once, the plan is built
        // against frames that are true and against gaps it has never seen, and the per-frame verifier
        // then rejects routes the re-planner keeps proposing because both read the same blind grid.
        // The samples therefore have to cover the slot INCLUSIVE OF BOTH ENDS - the boundary is where
        // one slot hands over to the next, and it is the one gap the neighbour cannot cover either.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SubSampleFrame_OneSample_IsTheSlotsOwnFrame()
        {
            Assert.AreEqual(F(0), WarmMath.SubSampleFrame(0, 8, 0, 1));
            Assert.AreEqual(F(24), WarmMath.SubSampleFrame(3, 8, 0, 1));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SubSampleFrame_TwoSamples_AreTheSlotsFirstAndLastFrame()
        {
            Assert.AreEqual(F(24), WarmMath.SubSampleFrame(3, 8, 0, 2));
            Assert.AreEqual(F(31), WarmMath.SubSampleFrame(3, 8, 1, 2));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SubSampleFrame_NeverLeavesItsOwnSlot()
        {
            const int stride = 7;

            for (var slot = 0; slot < 16; slot++)
            for (var samples = 1; samples <= 8; samples++)
            for (var sample = 0; sample < samples; sample++)
            {
                var frame = WarmMath.SubSampleFrame(slot, stride, sample, samples);

                Assert.GreaterOrEqual(frame, WarmMath.SlotToFrame(slot, stride));
                Assert.Less(frame, WarmMath.SlotToFrame(slot + 1, stride));
                Assert.AreEqual(slot, WarmMath.FrameToSlot(frame, stride));
            }
        }

        // A one-frame slot has one frame in it however many samples are asked for, and asking for
        // more must not walk into the next slot.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SubSampleFrame_StrideOfOne_IsAlwaysTheSameFrame()
        {
            for (var sample = 0; sample < 8; sample++)
                Assert.AreEqual(F(5), WarmMath.SubSampleFrame(5, 1, sample, 8));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SubSampleFrame_SamplesRiseWithTheSampleIndex()
        {
            var previous = -1;

            for (var sample = 0; sample < 4; sample++)
            {
                var frame = WarmMath.SubSampleFrame(2, 12, sample, 4);

                Assert.Greater(frame, previous);
                previous = frame;
            }
        }

        #endregion

        #region Step bias

        // THE TIE-BREAK THAT STOPS A FLAT REGION BEING DECIDED BY SCAN ORDER. Above the comfort
        // ceiling every reachable cell costs the same, so the kernel scan picks whichever corner it
        // met first - and two slots whose fields differ in the last decimal pick opposite corners,
        // which is the shiver. It is measured against the SLOT'S OWN REACH rather than a world
        // distance, so it means the same thing on a camera 20 units across and one 107 across.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void StepPenalty_StandingStill_CostsNothing()
            => Assert.AreEqual(0f, WarmMath.StepPenalty(0f, 4f, 0.02f), 1e-6f);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void StepPenalty_AtFullReach_IsTheWholeBias()
            => Assert.AreEqual(0.02f, WarmMath.StepPenalty(4f, 4f, 0.02f), 1e-6f);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void StepPenalty_PastFullReach_Saturates()
            => Assert.AreEqual(0.02f, WarmMath.StepPenalty(400f, 4f, 0.02f), 1e-6f);

        // The two ways it must contribute nothing at all, both of which the plan really produces: a
        // slot the level has taken control away on has no reach, and the bias itself is authored off.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void StepPenalty_WithNoReachOrNoBias_IsZero()
        {
            Assert.AreEqual(0f, WarmMath.StepPenalty(3f, 0f, 0.02f), 1e-6f);
            Assert.AreEqual(0f, WarmMath.StepPenalty(3f, 4f, 0f), 1e-6f);
        }

        // IT MUST NOT BE ABLE TO OUTWEIGH A REASON TO MOVE. Grace is what makes the bot drift at all;
        // a bias larger than the smallest grace term would cancel it and put the standing-still
        // defect back, one round after it was fixed.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void StepPenalty_IsSmallerThanTheShippedGrace()
        {
            const float bias = 0.02f;
            var grace = WarmMath.GraceCeiling(0.02f, 4f, 0.15f, 0.1f);

            Assert.Less(WarmMath.StepPenalty(10f, 4f, bias), grace);
        }

        #endregion

        #region Grace

        // GRACE IS A TIE-BREAK AND MUST STAY ONE. Comfort is a ceiling, so an open stretch is a flat
        // field and the plan has nothing to choose between cells; these three terms shape it so the
        // route drifts purposefully instead of settling wherever the scan order happened to land.
        // What they must never do is outweigh a real difference - which is the whole promise, and is
        // an inequality rather than a preference.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GraceReward_NeverExceedsItsOwnCeiling()
        {
            const float openness = 0.02f;
            const float influence = 4f;
            const float cameraWeight = 0.15f;
            const float wanderWeight = 0.1f;

            var ceiling = WarmMath.GraceCeiling(openness, influence, cameraWeight, wanderWeight);

            for (var x = 0; x <= 10; x++)
            for (var y = 0; y <= 10; y++)
                foreach (var clearance in new[] { -3f, 0f, 1.5f, influence, influence * 3f })
                foreach (var angle in new[] { 0f, 1f, 2f, 4f })
                {
                    var uv = new float2(x / 10f, y / 10f);
                    var wander = new float2(math.cos(angle), math.sin(angle));

                    var reward = WarmMath.GraceReward(clearance, influence, uv, openness,
                        cameraWeight, 0.5f, wander, wanderWeight);

                    Assert.LessOrEqual(math.abs(reward), ceiling + Tolerance);
                }
        }

        // The inequality that matters: however graceful a lethal cell is, it still costs a hit.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Grace_CanNeverTurnAHitIntoSomethingCheaperThanASafeCell()
        {
            const float comfort = 4f;
            const float penalty = 100000f;
            const float influence = 4f;

            var ceiling = WarmMath.GraceCeiling(0.02f, influence, 0.15f, 0.1f);

            // The best a lethal cell can look, against the worst a safe one can.
            var lethal = WarmMath.CellCost(0f, 0f, comfort, penalty) - ceiling;
            var safe = WarmMath.CellCost(0.001f, -influence, comfort, penalty) + ceiling;

            Assert.Greater(lethal, safe);
        }

        // And it must be able to break a tie, or it is not doing its job either. Two equally
        // comfortable cells at different places in the frame must not cost the same.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Grace_SeparatesTwoEquallyComfortableCells()
        {
            var centre = WarmMath.GraceReward(9f, 4f, new float2(0.5f, 0.5f), 0.02f, 0.15f, 0.5f,
                new float2(1f, 0f), 0.1f);
            var corner = WarmMath.GraceReward(9f, 4f, new float2(0.02f, 0.02f), 0.02f, 0.15f, 0.5f,
                new float2(1f, 0f), 0.1f);

            Assert.AreNotEqual(centre, corner);
        }

        #endregion

        #region Reach

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void WalkReach_IsSpeedTimesTime()
            => Assert.AreEqual(0.5f, WarmMath.WalkReach(15f, 1f / 30f), Tolerance);

        // A dash cannot last longer than the slot it is spent in, and the rest of that slot is walked.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void DashReach_ShorterThanTheSlot_DashesThenWalks()
            => Assert.AreEqual(50f * 0.2f + 10f * 0.3f,
                WarmMath.DashReach(10f, 50f, 0.2f, 0.5f), Tolerance);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void DashReach_LongerThanTheSlot_IsClampedToTheSlot()
            => Assert.AreEqual(50f * 0.1f, WarmMath.DashReach(10f, 50f, 0.2f, 0.1f), Tolerance);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void DashReach_AlwaysAtLeastAsFarAsWalking()
            => Assert.GreaterOrEqual(WarmMath.DashReach(10f, 50f, 0.2f, 0.5f),
                WarmMath.WalkReach(10f, 0.5f));

        #endregion

        #region Following

        // WHY A DASHED LEG IS NOT PACED, and it is the difference between the bot having a dash and
        // not having one. The game scales a cursor dash to the distance asked for and refuses one
        // under AvatarRules.MinDashFraction of the reach - one world unit - and a target lerped along
        // the leg is, at the instant the dash would launch, zero away, which is under any floor at
        // all. Both followers read the route through this.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void RouteTarget_WalkedLeg_IsPacedAlongIt()
        {
            var quarter = WarmMath.RouteTarget(float2.zero, new float2(8f, 0f), 0, 8, 2, false);

            Assert.AreEqual(2f, quarter.x, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void RouteTarget_DashedLeg_IsItsFarEndFromTheFirstFrame()
        {
            var to = new float2(8f, 0f);

            for (var frame = 0; frame <= 8; frame++)
                Assert.AreEqual(to.x, WarmMath.RouteTarget(float2.zero, to, 0, 8, frame, true).x,
                    Tolerance);
        }

        // The floor the game refuses a dash under, stated against the leg the follower actually aims
        // at: a paced target fails it for most of the slot, the leg's far end does not.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RouteTarget_PacedDashTarget_WouldBeUnderTheDashFloor()
        {
            var reach = AvatarMovement.GetDashReach(1f);
            var to = new float2(reach, 0f);

            var paced = WarmMath.RouteTarget(float2.zero, to, 0, 8, 0, false);
            var aimed = WarmMath.RouteTarget(float2.zero, to, 0, 8, 0, true);

            Assert.AreEqual(0f, AvatarMovement.ResolveDashFraction(math.length(paced), reach),
                Tolerance);
            Assert.AreEqual(1f, AvatarMovement.ResolveDashFraction(math.length(aimed), reach),
                Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void RouteTarget_PastTheLeg_ClampsToItsEnd()
        {
            var end = WarmMath.RouteTarget(float2.zero, new float2(8f, 0f), 0, 8, 99, false);

            Assert.AreEqual(8f, end.x, Tolerance);
        }

        #endregion
    }
}