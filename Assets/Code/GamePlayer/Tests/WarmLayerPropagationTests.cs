using BH.GamePlayer.Bots.Reflex;
using BH.GamePlayer.Bots.Warm;
using BH.GamePlayer.Bots.Warm.Jobs;
using BH.Shared.Transforms;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.GamePlayer.Tests
{
    // THE WHOLE-LEVEL PLAN, ONE LAYER AT A TIME. Execute is called directly rather than scheduled -
    // what needs pinning is the arithmetic, not Unity's scheduler, and nothing here has to build a
    // level to ask it. Same shape as the reflex bot's own job fixtures.
    //
    // THE RELATION UNDER TEST is one line:
    //
    //     cost[s][c] = ownCost(s, c) + min over c' reachable from c in one slot of cost[s+1][c']
    //
    // and every case below is a way of getting that wrong that would be invisible on screen: a plan
    // that trades a hit for comfort, a plan that reaches further than the avatar can walk, a plan that
    // reads the next layer through the wrong camera. All three produce a route that looks reasonable
    // and cannot be flown.

    /// <summary> <see cref="PropagateWarmLayerJob"/> - one layer of the warm bot's plan. </summary>
    [TestFixture]
    public class WarmLayerPropagationTests
    {
        private const float Tolerance = 1e-3f;

        /// <summary> An 8x8 grid over an 8x8 camera, so one cell is exactly one world unit and every
        /// distance in these tests can be read straight off the cell indices. </summary>
        private const int Size = 8;

        private const float Influence = 4f;
        private const float Comfort = 0f;
        private const float Penalty = 1000f;

        private static readonly int2 Resolution = new(Size, Size);
        private static int Cells => Size * Size;

        private static RectTransform2D Camera(float2 position = default)
        {
            var camera = RectTransform2D.Default;
            camera.position = position;
            camera.size = new float2(Size, Size);
            camera.scale = new float2(1f, 1f);
            camera.pivot = new float2(0.5f, 0.5f);
            return camera;
        }

        private static int Index(int x, int y) => ReflexMath.CellIndex(new int2(x, y), Resolution);

        // OWNED BY THE FIXTURE, NOT BY A `using`, and that is forced rather than stylistic: a
        // `using var` NativeArray is READONLY, so its indexer setter cannot be called - and every
        // case here writes a grid or a cost before it runs a layer.

        private NativeArray<int> _grids;
        private NativeArray<float> _costs;

        [SetUp]
        public void SetUp()
        {
            _grids = new NativeArray<int>(Cells * 2, Allocator.Temp);
            _costs = new NativeArray<float>(Cells * 2, Allocator.Temp);

            var clear = ReflexMath.EncodeClearance(Influence, Influence);
            for (var i = 0; i < _grids.Length; i++) _grids[i] = clear;
        }

        [TearDown]
        public void TearDown()
        {
            if (_grids.IsCreated) _grids.Dispose();
            if (_costs.IsCreated) _costs.Dispose();
        }

        private static PropagateWarmLayerJob Job(NativeArray<int> grids, NativeArray<float> costs,
            int nextBase, float reach, int2 kernel, RectTransform2D camera,
            RectTransform2D nextCamera, int slotBase = 0)
            => new()
            {
                Grids = grids,
                Costs = costs,
                SlotBase = slotBase,
                NextBase = nextBase,
                Resolution = Resolution,
                Camera = camera,
                NextCamera = nextCamera,
                Reach = reach,
                KernelCells = kernel,
                AvatarRadius = 0f,
                InfluenceRadius = Influence,
                EdgeWeight = 0f,
                Comfort = Comfort,
                HitPenalty = Penalty,
            };

        private static void RunLayer(PropagateWarmLayerJob job)
        {
            for (var i = 0; i < Cells; i++) job.Execute(i);
        }

        #region The last layer

        // It pays for itself and for nothing after it, which is what makes the backward relaxation
        // terminate - and what makes "the level ended" cost nothing rather than being unreachable.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void LastLayer_ClearCell_CostsNothing()
        {
            RunLayer(Job(_grids, _costs, -1, 1.5f, new int2(2, 2), Camera(), Camera()));

            Assert.AreEqual(0f, _costs[Index(4, 4)], Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void LastLayer_LethalCell_CostsAHit()
        {
            _grids[Index(4, 4)] = ReflexMath.EncodeClearance(-1f, Influence);

            RunLayer(Job(_grids, _costs, -1, 1.5f, new int2(2, 2), Camera(), Camera()));

            Assert.IsTrue(WarmMath.IsHit(_costs[Index(4, 4)], Penalty));
            Assert.IsFalse(WarmMath.IsHit(_costs[Index(0, 0)], Penalty));
        }

        #endregion

        #region Propagation

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ReachableCheaperCell_IsTaken()
        {
            // Next layer: everything expensive except one neighbour of (4, 4).
            for (var i = 0; i < Cells; i++) _costs[Cells + i] = 500f;
            _costs[Cells + Index(5, 4)] = 7f;

            RunLayer(Job(_grids, _costs, Cells, 1.5f, new int2(2, 2), Camera(), Camera()));

            Assert.AreEqual(7f, _costs[Index(4, 4)], Tolerance);
        }

        // THE DISC IS TESTED, NOT THE BOX. A square kernel would let the plan cut a corner the avatar
        // cannot, by up to a factor of root two - and every one of those is a waypoint the follower
        // then fails to reach on time.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ADiagonalOutsideTheDisc_IsNotReachable()
        {
            for (var i = 0; i < Cells; i++) _costs[Cells + i] = 500f;

            // The diagonal neighbour is 1.414 away; a reach of 1.2 does not get there, but a kernel
            // of one cell per axis would scan it.
            _costs[Cells + Index(5, 5)] = 1f;

            RunLayer(Job(_grids, _costs, Cells, 1.2f, new int2(1, 1), Camera(), Camera()));

            Assert.AreEqual(500f, _costs[Index(4, 4)], Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ACheapCellBeyondTheReach_IsIgnored()
        {
            for (var i = 0; i < Cells; i++) _costs[Cells + i] = 500f;
            _costs[Cells + Index(7, 4)] = 0f;

            RunLayer(Job(_grids, _costs, Cells, 1.5f, new int2(2, 2), Camera(), Camera()));

            Assert.AreEqual(500f, _costs[Index(4, 4)], Tolerance);
        }

        // A slot the level has taken control away on cannot be steered through, and a reach of zero is
        // exactly that statement - so the plan may only stand still.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ZeroReach_MayOnlyStandStill()
        {
            for (var i = 0; i < Cells; i++) _costs[Cells + i] = 500f;
            _costs[Cells + Index(4, 4)] = 3f;
            _costs[Cells + Index(5, 4)] = 0f;

            RunLayer(Job(_grids, _costs, Cells, 0f, int2.zero, Camera(), Camera()));

            Assert.AreEqual(3f, _costs[Index(4, 4)], Tolerance);
        }

        #endregion

        #region The promise

        // ZERO DAMAGE IS THE OBJECTIVE, NOT A PREFERENCE, and this is where that stops being a
        // sentence. Two layers are relaxed for real, back to front, over a grid whose only two ways
        // forward are a lethal cell and an uncomfortable detour - and the detour has to win however
        // uncomfortable it is made.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AHitIsNeverBoughtWithComfort()
        {
            // Layer 1 is lethal at (5, 4) and merely tight at (3, 4) - tight by the whole influence
            // radius, which is the worst a cell can be without being a hit.
            _grids[Cells + Index(5, 4)] = ReflexMath.EncodeClearance(-1f, Influence);
            _grids[Cells + Index(3, 4)] = ReflexMath.EncodeClearance(0.001f, Influence);

            // Layer 2 (the last) _costs nothing anywhere, so the whole difference comes from layer 1.
            RunLayer(Job(_grids, _costs, -1, 0f, int2.zero, Camera(), Camera(), Cells));

            var lethal = _costs[Cells + Index(5, 4)];
            var tight = _costs[Cells + Index(3, 4)];

            Assert.IsTrue(WarmMath.IsHit(lethal, Penalty));
            Assert.IsFalse(WarmMath.IsHit(tight, Penalty));
            Assert.Less(tight, lethal);

            // Everything else in that layer is made expensive, so the only two things worth stepping
            // to are the pair under test and the answer cannot be a third cell that happens to tie.
            for (var i = 0; i < Cells; i++)
            {
                if (i == Index(5, 4) || i == Index(3, 4)) continue;
                _costs[Cells + i] = 500f;
            }

            // Now layer 0, which may step to either. It must take the tight one, however much of the
            // clear route's own cost that buys.
            RunLayer(Job(_grids, _costs, Cells, 1.5f, new int2(2, 2), Camera(), Camera()));

            Assert.AreEqual(tight, _costs[Index(4, 4)], Tolerance);
            Assert.IsFalse(WarmMath.IsHit(_costs[Index(4, 4)], Penalty));
        }

        #endregion

        #region Cameras

        // A CELL INDEX MEANS A DIFFERENT PLACE IN EVERY SLOT, because the camera moves. The candidate
        // has to be resolved through the NEXT slot's own camera or the plan drifts with a camera it
        // already accounted for - which reads on screen as the bot walking off a correct route.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AMovedCamera_IsFollowedInWorldSpace()
        {
            for (var i = 0; i < Cells; i++) _costs[Cells + i] = 500f;

            // The next slot's camera has panned two units along x, so the world point under cell
            // (4, 4) of THIS slot sits under cell (2, 4) of that one.
            var next = Camera(new float2(2f, 0f));
            _costs[Cells + Index(2, 4)] = 11f;

            RunLayer(Job(_grids, _costs, Cells, 0f, int2.zero, Camera(), next));

            Assert.AreEqual(11f, _costs[Index(4, 4)], Tolerance);
        }

        #endregion
    }
}
