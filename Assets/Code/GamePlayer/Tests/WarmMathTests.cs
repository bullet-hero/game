using BH.GamePlayer.Bots.Warm;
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
