using BH.GamePlayer.Bots.Reflex;
using BH.GamePlayer.Utils;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace BH.GamePlayer.Bots.Reflex.Jobs
{
    // Route-true distance: one Dijkstra wave out of the avatar's cell answers every cell at once. Cost
    // orders cells and carries the blocking (BlockCost dwarfs any distance, so a clear route always beats
    // a blocked one, and when all are blocked the fewest lethal cells wins); Distance is the length walked.

    // Gated on BH_USE_BURST like every job here: Burst code is what a debugger cannot step into -
    // NOT for the VFX bug that BuildInstancesJob's TODO blamed for years, which is fixed - so a job
    // that ignores the define cannot be stepped into. REFLEX_BOT.md section 5: 22 ms managed, 0.6 compiled.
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

        /// <summary> Which cells a COLLIDER makes lethal, as opposed to the camera's own border: being
        /// swept off screen is not damage, so only these can refuse a route. Same distinction as the
        /// straight-line check this replaced (REFLEX_BOT.md section 4). </summary>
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

        // The wave stays GLOBAL: bounding it to the scan window was measured and reverted (REFLEX_BOT.md
        // section 5) - the detour that leaves the box and comes back is how the bot escapes.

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

                    // A cell is a wall when it closes BEFORE the avatar could get there, not merely when it
                    // closes: Forgive caps a lethal cell at zero, so `<= 0` erased the horizon (REFLEX_BOT.md
                    // s7). Only "closes" is modelled: "opens" needs waiting as a move and breaks the heap.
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
