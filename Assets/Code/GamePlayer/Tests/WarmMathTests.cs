using BH.GamePlayer.Bots.Warm;
using Unity.Mathematics;
using NUnit.Framework;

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
            Assert.AreEqual(0, WarmMath.FrameToSlot(2, 3));
            Assert.AreEqual(1, WarmMath.FrameToSlot(3, 3));
            Assert.AreEqual(1, WarmMath.FrameToSlot(5, 3));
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
    }
}
