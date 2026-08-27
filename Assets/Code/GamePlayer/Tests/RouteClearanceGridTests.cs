using BH.GamePlayer.Bots.Reflex;
using BH.GamePlayer.Bots.Reflex.Jobs;
using BH.GamePlayer.Jobs;
using BH.GamePlayer.Utils;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.GamePlayer.Tests
{
    // The wave on its own, away from anything that consumes it. A 9x9 grid of one-unit cells, so every
    // number below is countable by hand: an orthogonal step is 1, a diagonal is sqrt(2), and the whole
    // grid is eight steps across.

    /// <summary>
    /// <see cref="RouteClearanceGridJob"/>: what a route costs, what it refuses, and what it does when
    /// there is nothing left to refuse.
    /// </summary>
    public class RouteClearanceGridTests
    {
        private const int Size = 9;
        private static readonly int2 Resolution = new(Size, Size);

        private static int Index(int x, int y) => ReflexMath.CellIndex(new int2(x, y), Resolution);

        private sealed class Wave
        {
            public NativeArray<float> Clearance;
            public NativeArray<int> FirstHit;
            public NativeArray<float> Cost;
            public NativeArray<float> Distance;
            public NativeArray<int> From;

            private NativeArray<float> _scratchCost;
            private NativeArray<float> _scratchDistance;
            private NativeArray<int> _scratchFrom;
            private NativeArray<int> _heap;
            private NativeArray<int> _heapIndex;

            public static Wave Of(float clearance = 1f, int firstHit = int.MaxValue)
            {
                var cells = Size * Size;
                var wave = new Wave
                {
                    Clearance = new NativeArray<float>(cells, Allocator.Temp),
                    FirstHit = new NativeArray<int>(cells, Allocator.Temp),
                    Cost = new NativeArray<float>(cells, Allocator.Temp),
                    Distance = new NativeArray<float>(cells, Allocator.Temp),
                    From = new NativeArray<int>(cells, Allocator.Temp),
                    _scratchCost = new NativeArray<float>(cells, Allocator.Temp),
                    _scratchDistance = new NativeArray<float>(cells, Allocator.Temp),
                    _scratchFrom = new NativeArray<int>(cells, Allocator.Temp),
                    _heap = new NativeArray<int>(cells, Allocator.Temp),
                    _heapIndex = new NativeArray<int>(cells, Allocator.Temp),
                };

                for (var i = 0; i < cells; i++)
                {
                    wave.Clearance[i] = clearance;
                    wave.FirstHit[i] = firstHit;
                }

                return wave;
            }

            /// <summary> Makes one cell lethal - negative AND owned by a collider, which is the only
            /// combination a route refuses. </summary>
            public Wave Block(int x, int y)
            {
                Clearance[Index(x, y)] = -1f;
                FirstHit[Index(x, y)] = 0;
                return this;
            }

            /// <summary> Negative because the camera is leaving it behind, which is not a refusal. </summary>
            public Wave Offscreen(int x, int y)
            {
                Clearance[Index(x, y)] = -1f;
                FirstHit[Index(x, y)] = int.MaxValue;
                return this;
            }

            public Wave Run(int x = 4, int y = 4)
            {
                new RouteClearanceGridJob
                {
                    Collapsed = Clearance,
                    FirstHit = FirstHit,
                    Resolution = Resolution,
                    CellSize = new float2(1f, 1f),
                    Origin = new int2(x, y),
                    RouteCost = Cost,
                    RouteDistance = Distance,
                    RouteFrom = From,
                    Cost = _scratchCost,
                    Distance = _scratchDistance,
                    From = _scratchFrom,
                    Heap = _heap,
                    HeapIndex = _heapIndex,
                }.Execute();

                return this;
            }

            public bool Blocked(int x, int y) => Cost[Index(x, y)] >= RouteClearanceGridJob.BlockCost;
            public float DistanceTo(int x, int y) => Distance[Index(x, y)];

            public void Dispose()
            {
                Clearance.Dispose();
                FirstHit.Dispose();
                Cost.Dispose();
                Distance.Dispose();
                From.Dispose();
                _scratchCost.Dispose();
                _scratchDistance.Dispose();
                _scratchFrom.Dispose();
                _heap.Dispose();
                _heapIndex.Dispose();
            }
        }

        #region Distances

        /// <summary> On a clear grid a route is the straight-line distance, to the precision eight
        /// directions allow. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Route_OnAClearGrid_IsTheOctileDistance()
        {
            var wave = Wave.Of().Run();
            try
            {
                Assert.AreEqual(0f, wave.DistanceTo(4, 4), 1e-4f, "the origin costs nothing");
                Assert.AreEqual(1f, wave.DistanceTo(5, 4), 1e-4f);
                Assert.AreEqual(math.SQRT2, wave.DistanceTo(5, 5), 1e-4f);
                Assert.AreEqual(4f, wave.DistanceTo(8, 4), 1e-4f);
                Assert.AreEqual(4f * math.SQRT2, wave.DistanceTo(8, 8), 1e-4f);
            }
            finally
            {
                wave.Dispose();
            }
        }

        /// <summary> Every cell is reached, so nothing is left at the sentinel. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Route_OnAClearGrid_ReachesEveryCell()
        {
            var wave = Wave.Of().Run();
            try
            {
                for (var i = 0; i < wave.Distance.Length; i++)
                    Assert.Less(wave.Distance[i], float.MaxValue, $"cell {i} was never reached");
            }
            finally
            {
                wave.Dispose();
            }
        }

        #endregion

        #region Blocking

        // ONE LETHAL CELL COSTS MORE THAN A DETOUR AROUND THE WHOLE GRID. That single inequality is
        // what makes "go round the side" the ordinary answer rather than a special case.

        /// <summary> A wall with a gap is routed through the gap, not through the wall. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Route_AroundAWallWithAGap_GoesThroughTheGap()
        {
            var wave = Wave.Of();
            try
            {
                // A full-height wall at x=5 except for one hole at the top.
                for (var y = 0; y < Size - 1; y++) wave.Block(5, y);
                wave.Run();

                Assert.IsFalse(wave.Blocked(8, 4), "the gap makes the far side reachable");
                Assert.Greater(wave.DistanceTo(8, 4), 4f,
                    "and reaching it the long way must cost more than walking straight at it");
            }
            finally
            {
                wave.Dispose();
            }
        }

        /// <summary> Seal the gap and the far side is blocked, however short the straight line. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Route_ThroughASealedWall_IsBlocked()
        {
            var wave = Wave.Of();
            try
            {
                for (var y = 0; y < Size; y++) wave.Block(5, y);
                wave.Run();

                Assert.IsTrue(wave.Blocked(8, 4));
                Assert.IsFalse(wave.Blocked(3, 4), "the near side is untouched");
            }
            finally
            {
                wave.Dispose();
            }
        }

        /// <summary> A single lethal cell is stepped around, and the step around it is a diagonal
        /// rather than a refusal. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Route_PastOneLethalCell_TakesTheDiagonal()
        {
            var wave = Wave.Of().Block(5, 4).Run();
            try
            {
                Assert.IsFalse(wave.Blocked(6, 4));
                Assert.AreEqual(2f * math.SQRT2, wave.DistanceTo(6, 4), 1e-4f,
                    "two diagonals round it, not two steps through it");
            }
            finally
            {
                wave.Dispose();
            }
        }

        #endregion

        #region What is not a wall

        // THE CAMERA IS NOT A WALL. Both read as negative clearance and only FirstHit tells them apart -
        // blocking on the clearance alone would wall the bot in behind a moving camera on every side
        // and pin it to the cell it stands in. Section 9.9 made this distinction once already, for the
        // straight-line check the route replaced.

        /// <summary> A cell the border is about to sweep is routed through freely. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Route_ThroughCellsTheCameraIsLeaving_IsNotBlocked()
        {
            var wave = Wave.Of();
            try
            {
                for (var y = 0; y < Size; y++) wave.Offscreen(5, y);
                wave.Run();

                Assert.IsFalse(wave.Blocked(8, 4), "leaving the frame is not damage");
                Assert.AreEqual(4f, wave.DistanceTo(8, 4), 1e-4f, "and costs no detour either");
            }
            finally
            {
                wave.Dispose();
            }
        }

        /// <summary> The origin is never charged for the cell it starts in, which is what keeps a bot
        /// standing inside something from having no route anywhere. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Route_StartingInsideSomething_StillLeaves()
        {
            var wave = Wave.Of().Block(4, 4).Run();
            try
            {
                Assert.IsFalse(wave.Blocked(4, 4), "the cell it is standing in is not a toll");
                Assert.IsFalse(wave.Blocked(6, 4), "and everything clear beyond it stays reachable");
            }
            finally
            {
                wave.Dispose();
            }
        }

        #endregion

        #region Minimising the damage

        /// <summary> With every route blocked the costs stay comparable, and the cheapest is the one
        /// crossing the fewest lethal cells. Damage minimisation is not a second mode. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Route_WhenEverythingIsBlocked_PrefersTheFewestCrossings()
        {
            var wave = Wave.Of();
            try
            {
                // Two walls to the right, one to the left.
                for (var y = 0; y < Size; y++)
                {
                    wave.Block(5, y);
                    wave.Block(6, y);
                    wave.Block(3, y);
                }

                wave.Run();

                var right = wave.Cost[Index(7, 4)];
                var left = wave.Cost[Index(2, 4)];

                Assert.Less(left, right, "one wall to cross beats two");
                Assert.GreaterOrEqual(right - left, RouteClearanceGridJob.BlockCost * 0.5f,
                    "and the gap between them is a whole crossing, not a matter of distance");
            }
            finally
            {
                wave.Dispose();
            }
        }

        #endregion

        #region The route back

        /// <summary> Every reached cell chains back to the origin, which is what walking the first step
        /// out of RouteFrom depends on. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Route_EveryCell_ChainsBackToTheOrigin()
        {
            var wave = Wave.Of().Block(5, 3).Block(5, 4).Block(5, 5).Run();
            try
            {
                var origin = Index(4, 4);
                for (var i = 0; i < wave.From.Length; i++)
                {
                    var at = i;
                    var guard = 0;
                    while (at != origin && wave.From[at] >= 0 && guard++ < wave.From.Length)
                        at = wave.From[at];

                    Assert.AreEqual(origin, at, $"cell {i} does not chain back to where the wave began");
                }
            }
            finally
            {
                wave.Dispose();
            }
        }

        #endregion
    }
}
