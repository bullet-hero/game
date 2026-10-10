using System.Runtime.CompilerServices;
using System.Threading;
using BH.Core.Models.States;
using BH.GamePlayer.Bots.Reflex;
using BH.GamePlayer.Models;
using BH.GamePlayer.Utils;
using BH.SDK.Models.Primitives;
using BH.Shared.Collections;
using BH.SDK.Transforms;
using BH.Shared.Utils;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace BH.GamePlayer.Bots.Reflex.Jobs
{
    // One frame's colliders turned into one slot's clearance grid (saturated at the influence radius).
    // It SCATTERS over shapes, not gathers over cells, and iterates with CollisionCircleShapeJob's four
    // guards: a plain-count loop sees the opaque pool only. Docs/Bots/REFLEX_BOT.md section 2.

    // Gated on BH_USE_BURST like every job here: Burst code is what a debugger cannot step into -
    // NOT for the VFX bug that BuildInstancesJob's TODO blamed for years, which is fixed - so a job
    // that ignores the define cannot be stepped into. REFLEX_BOT.md section 5: 22 ms managed, 0.6 compiled.
#if BH_USE_BURST
    [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low,
        Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
    public struct RasterizeClearanceGridJob : IJobParallelFor
    {
        [ReadOnly] public ShapeIndexSpace ShapeSpace;
        [ReadOnly] public NativeArray<int> ShapeIndex2Index;
        [ReadOnly] public NativeArray<ShapeId> ColliderIds;
        [ReadOnly] public NativeArray<bool> GlobalActiveMasks;
        [ReadOnly] public NativeArray<RectTransform2D> GlobalTransforms;
        [ReadOnly] public NativeListedHashMap<ShapeId, TriangleShapeState> CompositeShapes;

        /// <summary> The camera this slot's grid is laid over - its OWN, not the live one. </summary>
        [ReadOnly] public RectTransform2D CameraTransform;

        [ReadOnly] public int2 Resolution;

        /// <summary> Index of this slot's first cell inside the ring. </summary>
        [ReadOnly] public int SlotBase;

        [ReadOnly] public float InfluenceRadius;
        [ReadOnly] public bool UseTriangleDistance;

        /// <summary> Whether a cell no shape can improve is skipped before it is paid for. Off is the
        /// behaviour before that optimisation, kept so its contribution can be measured on its own
        /// rather than argued about. </summary>
        [ReadOnly] public bool SkipSettledCells;

        // Every shape writes wherever its own footprint lands, which is never the index it was
        // scheduled at - hence the attribute, exactly as BuildInstancesJob carries it for the same
        // reason. Correctness across the overlap comes from the atomic below, not from the ranges.
        [NativeDisableParallelForRestriction] public NativeArray<int> Cells;

        // Wall-clock cannot judge an optimisation (an unfocused Unity is throttled), so Work is a function
        // of level, seed and tick alone: [0] cells entered, [1] closest-point solves. One Interlocked.Add
        // per shape, so counting cannot distort what it measures. REFLEX_BOT.md section 2.

        /// <summary> Deterministic work tally: [0] cells entered, [1] triangle solves, [2] shapes that
        /// survived the four guards, [3] CAS retries lost; the last two separate SCHEDULING (many dead
        /// indices) from CONTENTION (many shapes fighting over the cells). </summary>
        [NativeDisableParallelForRestriction] public NativeArray<long> Work;

        /// <summary> Triangles a shape may cache in world space for its own footprint. The built-in
        /// catalogue tops out at 64, for a 32-gon outline. </summary>
        private const int MaxCachedTriangles = 128;

        public unsafe void Execute(int shapeIndex)
        {
            // The two pools sit at opposite ends of one index space, so the slots between them are
            // not objects - see ShapeIndexSpace.
            if (!ShapeSpace.IsLive(shapeIndex)) return;

            var colliderId = ColliderIds[shapeIndex];
            if (!colliderId.IsEnabled()) return;

            var instanceIndex = ShapeIndex2Index[shapeIndex];
            if (!GlobalActiveMasks[instanceIndex]) return;

            var transform = GlobalTransforms[instanceIndex];
            if (!TryResolveCellRange(transform, out var min, out var max)) return;

            var centre = transform.GetCenterPoint();
            var halfExtents = math.abs(transform.FullSize) * 0.5f;
            var rotation = transform.rotation;

            // Fetched unconditionally: the box's two sides need it for different reasons. AN EMPTY SLICE
            // MUST DISABLE BOTH refinements - no triangles is infinitely far, which erases the collider;
            // the box is the fallback and is never wrong in the dangerous direction.
            var triangles = CompositeShapes.GetSlice(colliderId);
            var hasTriangles = triangles.Length > 0;
            math.sincos(rotation, out var sin, out var cos);

            // Triangles are authored in LOCAL space: transformed once per shape, not once per cell. A soup
            // larger than the stack buffer falls back to per-cell transforms (a job has no allocator).
            var cached = stackalloc TriangleShapeState[MaxCachedTriangles];
            var bounds = stackalloc float4[MaxCachedTriangles];
            var cachedCount = 0;

            if (hasTriangles && triangles.Length <= MaxCachedTriangles)
            {
                cachedCount = triangles.Length;
                for (var i = 0; i < cachedCount; i++)
                {
                    var global = transform.LocalToGlobalFast(triangles[i], sin, cos);
                    cached[i] = global;

                    // xy is the lower corner, zw the upper - see RejectedByBounds for what it buys.
                    var lo = math.min(global.point1, math.min(global.point2, global.point3));
                    var hi = math.max(global.point1, math.max(global.point2, global.point3));
                    bounds[i] = new float4(lo, hi);
                }
            }

            var cellsEntered = 0L;
            Solves = 0;
            Retries = 0;

            for (var y = min.y; y <= max.y; y++)
            for (var x = min.x; x <= max.x; x++)
            {
                var cell = new int2(x, y);
                var cellIndex = SlotBase + ReflexMath.CellIndex(cell, Resolution);

                // A cell this shape cannot improve is a cell it must not pay for: the grid is an atomic MIN,
                // so a shape whose answer is already the larger one changes nothing. Both skips are exact
                // (bar the ULP caveat below).
                var current = SkipSettledCells ? ReadCell(cellIndex) : int.MaxValue;

                // At the floor already (encoded 0 IS clearance -InfluenceRadius, see EncodeClearance),
                // so nothing can lower it and not even the box distance is worth computing.
                if (current == 0) continue;

                var point = ReflexMath.UvToWorld(ReflexMath.CellCentreUv(cell, Resolution), CameraTransform);

                var distance = ReflexMath.SignedBoxDistance(point, centre, halfExtents, rotation);
                if (distance >= InfluenceRadius) continue;

                // The box CONTAINS the shape, so its distance is a lower bound on the refined one, inside and
                // out. NOT bit-exact: EncodeClearance round-trips through float32, so a stored value can be a
                // ULP off - enough to change a chaotic run's trace fingerprint (REFLEX_BOT.md section 5).
                if (SkipSettledCells
                    && distance >= ReflexMath.DecodeClearance(current, InfluenceRadius)) continue;

                // The two sides of the box ask different questions, and only the OUTSIDE (pessimistic, behind
                // UseTriangleDistance) is optional. INSIDE the box is WRONG for a hollow collider (a phantom
                // filling the room), so it always runs. REFLEX_BOT.md section 2 has the numbers.
                if (hasTriangles)
                {
                    if (distance <= 0f)
                        distance = InsideBoxDistance(point, transform, triangles, cached, bounds,
                            cachedCount, distance, sin, cos);
                    else if (UseTriangleDistance)
                        distance = RefineByTriangles(point, transform, triangles, cached, bounds,
                            cachedCount, distance, sin, cos);
                }

                cellsEntered++;
                AtomicMin(cellIndex, ReflexMath.EncodeClearance(distance, InfluenceRadius));
            }

            AddWork(cellsEntered, Solves);
        }

        // A FIELD RATHER THAN A REF PARAMETER THREADED THROUGH FOUR SIGNATURES: the job struct is a
        // per-worker COPY, so this is worker-local by construction and needs no synchronisation until
        // the one add below.

        /// <summary> Closest-point solves the shape being rasterized has paid for. </summary>
        private int Solves;

        /// <summary> CompareExchange attempts the shape lost to another worker and had to repeat. </summary>
        private int Retries;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private unsafe void AddWork(long cells, long solves)
        {
            if (Work.Length < 4) return;

            var basePtr = (long*)NativeArrayUnsafeUtility.GetUnsafePtr(Work);
            Interlocked.Add(ref *basePtr, cells);
            Interlocked.Add(ref *(basePtr + 1), solves);
            Interlocked.Add(ref *(basePtr + 2), 1L);
            Interlocked.Add(ref *(basePtr + 3), Retries);
        }

        // World AABB of the rotated box grown by the influence radius, in this slot's uv, as FOUR corners:
        // a rotated camera turns it into a rotated quad, and two corners would clip the diagonal.

        private bool TryResolveCellRange(in RectTransform2D transform, out int2 min, out int2 max)
        {
            min = default;
            max = default;
            if (!ReflexMath.IsUsableCamera(CameraTransform)) return false;

            var aabb = transform.GetAABB();
            var lo = aabb.Min - InfluenceRadius;
            var hi = aabb.Max + InfluenceRadius;

            var uvMin = new float2(float.MaxValue, float.MaxValue);
            var uvMax = new float2(float.MinValue, float.MinValue);
            for (var corner = 0; corner < 4; corner++)
            {
                var world = new float2((corner & 1) == 0 ? lo.x : hi.x, (corner & 2) == 0 ? lo.y : hi.y);
                var uv = ReflexMath.WorldToUv(world, CameraTransform);
                uvMin = math.min(uvMin, uv);
                uvMax = math.max(uvMax, uv);
            }

            if (uvMax.x < 0f || uvMax.y < 0f || uvMin.x > 1f || uvMin.y > 1f) return false;

            // THE GRID IS THE ONLY BOUND: a per-shape cap trimmed a screen-filling collider to its middle
            // columns and left the rest "clear" while the bot sat inside it. Shrink the grid instead.
            min = ReflexMath.ClampCell(ReflexMath.UvToCell(uvMin, Resolution), Resolution);
            max = ReflexMath.ClampCell(ReflexMath.UvToCell(uvMax, Resolution), Resolution);

            return true;
        }

        /// <summary> The exact distance to the collider's triangles, using the box distance as the
        /// lower bound it provably is - once a triangle reaches it, nothing else can do better. </summary>
        private unsafe float RefineByTriangles(float2 point, in RectTransform2D transform,
            NativeSlice<TriangleShapeState> triangles, TriangleShapeState* cached, float4* bounds,
            int cachedCount, float lowerBound, float sin, float cos)
        {
            var best = InfluenceRadius;
            var count = cachedCount > 0 ? cachedCount : triangles.Length;

            for (var i = 0; i < count; i++)
            {
                // The walk is cheap only when a triangle contains the point; a HOLLOW collider makes every
                // cell walk the whole soup (30-66 ms a tick). A bounds reject is exact: it is the true
                // distance to the triangle's bounding box, which no point of the triangle can beat.
                if (cachedCount > 0 && RejectedByBounds(point, bounds[i], best)) continue;

                var global = cachedCount > 0
                    ? cached[i]
                    : transform.LocalToGlobalFast(triangles[i], sin, cos);

                Solves++;
                var closest = TriangleUtils.GetClosestPointOnTriangle(point,
                    global.point1, global.point2, global.point3);

                best = math.min(best, math.distance(point, closest));
                if (best <= lowerBound) return lowerBound;
            }

            return best;
        }

        /// <summary> Whether a triangle's own bounding box is already further than the best distance
        /// found so far, in which case the triangle cannot improve on it. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool RejectedByBounds(float2 point, float4 box, float best)
        {
            var outside = math.max(box.xy - point, point - box.zw);
            return math.lengthsq(math.max(outside, 0f)) >= best * best;
        }

        /// <summary> Inside the collider's box: the box depth when the point really is in the shape,
        /// the distance out to it when the point sits in a hole. </summary>
        private unsafe float InsideBoxDistance(float2 point, in RectTransform2D transform,
            NativeSlice<TriangleShapeState> triangles, TriangleShapeState* cached, float4* bounds,
            int cachedCount, float boxDepth, float sin, float cos)
        {
            // Lower bound zero, so the walk stops at the first triangle that CONTAINS the point -
            // which is the first one for a filled shape, i.e. the common case costs one test.
            var toShape = RefineByTriangles(point, transform, triangles, cached, bounds,
                cachedCount, 0f, sin, cos);

            return toShape > 0f ? toShape : boxDepth;
        }

        // Lock-free min over a shared cell: over non-negative floats the signed int order IS the float
        // order, and EncodeClearance folds everything else onto +0 (the sign bit is the whole trap).

        /// <summary> The cell as it stands, racily. Only ever used to SKIP work: another thread
        /// lowering it between this read and the write can only make the skip more correct, and the
        /// write itself is the atomic below. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private unsafe int ReadCell(int index)
            => Volatile.Read(ref *((int*)NativeArrayUnsafeUtility.GetUnsafePtr(Cells) + index));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private unsafe void AtomicMin(int index, int encoded)
        {
            var slot = (int*)NativeArrayUnsafeUtility.GetUnsafePtr(Cells) + index;

            var current = Volatile.Read(ref *slot);
            while (encoded < current)
            {
                var prior = Interlocked.CompareExchange(ref *slot, encoded, current);
                if (prior == current) return;

                Retries++;
                current = prior;
            }
        }
    }
}