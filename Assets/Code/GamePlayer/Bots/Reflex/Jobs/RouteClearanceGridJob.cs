using BH.GamePlayer.Bots.Reflex;
using BH.GamePlayer.Utils;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace BH.GamePlayer.Bots.Reflex.Jobs
{
    // HOW FAR EVERY CELL REALLY IS, rather than how far away it looks.
    //
    // Everything before this measured reach as a straight line and then patched the consequences: a
    // disc that says "within ten units" of a cell behind a wall, a sampled segment that says "not that
    // one" without saying which one instead, an escape hatch for the case where refusing everything
    // left nothing. All three exist because the bot had no idea what a ROUTE was.
    //
    // One wave of Dijkstra out of the cell the avatar stands in answers it for every cell at once,
    // which is the whole reason this is affordable at all: it is not a query per candidate, it is one
    // pass. 32x18 cells with eight neighbours each is about 4600 relaxations - microseconds against
    // the couple of milliseconds the rasterizer already spends.
    //
    // CROSSING ONE LETHAL CELL COSTS MORE THAN A DETOUR AROUND THE WHOLE GRID. That is the entire
    // ordering: BlockCost dwarfs any distance the grid can hold, so a route that stays clear always
    // beats a route that does not, however far it goes. And when every route is blocked - the bot is
    // inside something - the costs stay comparable and the cheapest is the one crossing the FEWEST
    // lethal cells. Damage minimisation is not a second mode here either; it is what the same number
    // degrades into.
    //
    // Two numbers come back per cell because they answer different questions. Cost orders them and
    // carries the blocking; Distance is the actual length walked, and it is what the reach test needs -
    // a cell whose route is long is out of reach, and a cell whose route is blocked is out of reach for
    // walking but not for a dash with i-frames.

    // THE GATE IS A DEBUGGING SWITCH, AND THESE JOBS OBEY IT LIKE EVERY OTHER ONE. Exempting them was
    // tried and reverted: the number it produced was right and the shape was wrong. `BH_USE_BURST` is
    // absent from Player Settings because Burst-compiled code is what a debugger cannot step into -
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
    public struct RouteClearanceGridJob : IJob
    {
        /// <summary> What one lethal cell on the way costs. Larger than any distance the grid can
        /// hold, so the comparison is lexicographic in practice: fewest blocked cells first, shortest
        /// route second. </summary>
        public const float BlockCost = 1e6f;

        [ReadOnly] public NativeArray<float> Collapsed;

        /// <summary> Which cells a COLLIDER makes lethal, as opposed to the camera's own border. Only
        /// the first is a thing a route can be refused for - being swept off screen is not damage, and
        /// blocking on the clearance alone would wall the bot in behind a moving camera on every side
        /// and pin it to the cell it stands in. Docs/Bots/REFLEX_BOT.md §4 makes this distinction once
        /// already, for the straight-line check this replaced. </summary>
        [ReadOnly] public NativeArray<int> FirstHit;

        [ReadOnly] public int2 Resolution;

        /// <summary> World size of one cell, so a route's length comes back in world units. </summary>
        [ReadOnly] public float2 CellSize;

        // THE TWO NUMBERS THAT TURN A ROUTE'S LENGTH INTO A DATE. Everything else here is geometry;
        // these are what let the block test ask WHEN rather than WHETHER. See the relaxation below.

        /// <summary> World units the avatar covers in a second of walking. Zero disables the timing
        /// entirely and the test degrades to "lethal anywhere in the window", which is what this job
        /// did before. </summary>
        [ReadOnly] public float WalkSpeed;

        /// <summary> How far apart two ring slots are, in REAL seconds - the unit FirstHit counts
        /// in. </summary>
        [ReadOnly] public float SecondsPerSlot;

        /// <summary> Where the wave starts - the cell the avatar occupies. </summary>
        [ReadOnly] public int2 Origin;

        // BOUNDING THIS TO THE SCAN'S OWN WINDOW WAS TRIED AND REVERTED. It saves an initialise and a
        // copy of every cell outside the box plus the wave that would have flooded them, and every one
        // of those cells is one the reach filter throws away unread - so it looks free. It cost
        // weathergirl two hits (5 -> 7) and volcano none.
        //
        // What it gives up is the detour that leaves the box and comes back, and that turns out to be
        // how the bot gets out of the sections it is still dying in. The wave stays global.

        /// <summary> Ordering: distance plus BlockCost per lethal cell entered. </summary>
        [WriteOnly] public NativeArray<float> RouteCost;

        /// <summary> Length of that route in world units, ignoring what it cost to pass. </summary>
        [WriteOnly] public NativeArray<float> RouteDistance;

        /// <summary> Previous cell on the route, or -1. Walked backwards to find the first STEP, which
        /// is what the bot actually steers by. </summary>
        [WriteOnly] public NativeArray<int> RouteFrom;

        // Scratch, allocated once by the caller and never freed - the same discipline as the ring.
        public NativeArray<float> Cost;
        public NativeArray<float> Distance;
        public NativeArray<int> From;
        public NativeArray<int> Heap;
        public NativeArray<int> HeapIndex;

        public void Execute()
        {
            var count = Resolution.x * Resolution.y;
            for (var i = 0; i < count; i++)
            {
                Cost[i] = float.MaxValue;
                Distance[i] = float.MaxValue;
                From[i] = -1;
                HeapIndex[i] = -1;
            }

            var origin = ReflexMath.CellIndex(ReflexMath.ClampCell(Origin, Resolution), Resolution);
            Cost[origin] = 0f;
            Distance[origin] = 0f;

            var size = 0;
            Push(ref size, origin);

            var orthogonal = math.abs(CellSize);
            var diagonal = math.length(orthogonal);

            while (size > 0)
            {
                var cell = Pop(ref size);
                var from = ReflexMath.CellOf(cell, Resolution);
                var cost = Cost[cell];
                var distance = Distance[cell];

                for (var dy = -1; dy <= 1; dy++)
                for (var dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0) continue;

                    var next = from + new int2(dx, dy);
                    if (next.x < 0 || next.y < 0 || next.x >= Resolution.x || next.y >= Resolution.y)
                        continue;

                    var index = ReflexMath.CellIndex(next, Resolution);

                    // The step is charged by where it LANDS, never by where it left: a cell is entered
                    // once and its danger is a property of standing in it.
                    var step = dx == 0 ? orthogonal.y : dy == 0 ? orthogonal.x : diagonal;

                    // A CELL IS A WALL WHEN IT CLOSES BEFORE THE AVATAR COULD GET THERE, AND NOT
                    // MERELY WHEN IT CLOSES. What this test used to read was
                    // `Collapsed[index] <= 0f`, and that erased the horizon from the route entirely -
                    // by arithmetic rather than by judgement.
                    //
                    // ReflexMath.Forgive caps a lethal cell AT ZERO, deliberately (see its header:
                    // the magnitude of a future hit means nothing, only its date does). The slack a
                    // far slot is forgiven is `(1 - e^(-t/DecaySeconds)) * InfluenceRadius`, which at
                    // the end of a 1.5 s horizon with DecaySeconds 0.75 is 6.84 of 8 - so a cell whose
                    // ONLY problem is a hit 1.45 seconds away collapses to exactly 0.0. And
                    // `0.0 <= 0.0` is true. The ceiling of the forgiveness and the threshold of the
                    // route were the same number, so a cell that closes in a second and a half blocked
                    // a route exactly as hard as one the avatar is standing inside right now.
                    //
                    // That is why the horizon kept failing to pay for itself in ways the docs record
                    // as mysteries: a finer grid sees more and the route threw the extra sight away;
                    // DecaySeconds answered non-monotonically because the slack only ever moved the
                    // positive branch; and weathergirl reported NOWHERE TO GO on ticks whose own
                    // `safeCells` was not zero.
                    //
                    // The date is read off FirstHit, which is written from the obstacle term alone -
                    // the same reason PickReflexTargetJob reads `cornered` off it rather than off the
                    // clearance, so a moving camera cannot make every cell a wall. The margin is one
                    // slot, rounded against the avatar.
                    //
                    // ONLY THE "CLOSES" DIRECTION IS MODELLED, and that is what keeps Dijkstra
                    // correct: a later arrival can only ever add walls, so the cost stays
                    // non-decreasing in the distance already walked. The opposite - a cell lethal now
                    // that OPENS by the time the avatar reaches it - needs waiting as a move and
                    // breaks the FIFO property this heap relies on. It is deliberately not modelled.
                    var arrival = WalkSpeed > 0f
                        ? (distance + step) / WalkSpeed
                        : 0f;

                    var lethal = FirstHit[index] != int.MaxValue
                                 && FirstHit[index] * SecondsPerSlot <= arrival + SecondsPerSlot;

                    var candidate = cost + step + (lethal ? BlockCost : 0f);
                    if (candidate >= Cost[index]) continue;

                    Cost[index] = candidate;
                    Distance[index] = distance + step;
                    From[index] = cell;
                    Push(ref size, index);
                }
            }

            for (var i = 0; i < count; i++)
            {
                RouteCost[i] = Cost[i];
                RouteDistance[i] = Distance[i];
                RouteFrom[i] = From[i];
            }
        }

        // A plain binary heap with a position index, so a cell already queued is moved up rather than
        // queued twice. At a few hundred cells the constant matters more than the asymptotics, and
        // this keeps the whole pass allocation-free.

        private void Push(ref int size, int cell)
        {
            var at = HeapIndex[cell];
            if (at < 0)
            {
                at = size++;
                Heap[at] = cell;
                HeapIndex[cell] = at;
            }

            SiftUp(at);
        }

        private int Pop(ref int size)
        {
            var top = Heap[0];
            HeapIndex[top] = -1;

            size--;
            if (size > 0)
            {
                var moved = Heap[size];
                Heap[0] = moved;
                HeapIndex[moved] = 0;
                SiftDown(0, size);
            }

            return top;
        }

        private void SiftUp(int at)
        {
            while (at > 0)
            {
                var parent = (at - 1) / 2;
                if (Cost[Heap[parent]] <= Cost[Heap[at]]) break;
                Swap(parent, at);
                at = parent;
            }
        }

        private void SiftDown(int at, int size)
        {
            while (true)
            {
                var left = at * 2 + 1;
                if (left >= size) break;

                var smallest = left;
                var right = left + 1;
                if (right < size && Cost[Heap[right]] < Cost[Heap[left]]) smallest = right;
                if (Cost[Heap[at]] <= Cost[Heap[smallest]]) break;

                Swap(at, smallest);
                at = smallest;
            }
        }

        private void Swap(int a, int b)
        {
            (Heap[a], Heap[b]) = (Heap[b], Heap[a]);
            HeapIndex[Heap[a]] = a;
            HeapIndex[Heap[b]] = b;
        }
    }
}
