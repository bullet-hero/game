using System.Runtime.CompilerServices;
using System.Threading;
using BH.Core.Models.States;
using BH.GamePlayer.Bots.Reflex;
using BH.GamePlayer.Models;
using BH.GamePlayer.Utils;
using BH.SDK.Models.Primitives;
using BH.Shared.Collections;
using BH.Shared.Transforms;
using BH.Shared.Utils;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace BH.GamePlayer.Bots.Reflex.Jobs
{
    // One frame's colliders turned into one slot's clearance grid: for every cell, how far the nearest
    // collider is, saturated at the influence radius.
    //
    // It SCATTERS over shapes rather than gathering over cells, and that is the difference between
    // affordable and not. Gathering is O(cells * shapes) with a triangle loop inside - 576 cells over
    // 500 shapes is 288k tests for ONE slot of ONE tick. Scattering is bounded by the influence
    // radius instead: a shape touches (2R / cellSize)^2 cells and no more, whatever else is on screen.
    //
    // Scattering per TRIANGLE was considered and rejected, though its bounds are tighter: every
    // triangle would re-inflate by R independently, so a 128-triangle collider would cost 128 discs
    // instead of one - strictly worse for exactly the shapes that motivate the idea.
    //
    // The iteration itself is NOT this job's own invention: the four guards below are copied from
    // CollisionCircleShapeJob, and the reason is in ShapeIndexSpace's own header. A loop over a plain
    // count sees the opaque pool only, and a bot that cannot see transparent objects walks into them
    // with nothing on screen or in a log to explain it.

    // THE GATE IS A DEBUGGING SWITCH, AND THESE JOBS OBEY IT LIKE EVERY OTHER ONE. Exempting them was
    // tried and reverted: the number it produced was right and the shape was wrong. `BH_USE_BURST` is
    // renamed out in ProjectSettings because Burst-compiled code is what a debugger cannot step into -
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

        // WALL-CLOCK CANNOT ANSWER "DID THAT OPTIMISATION HELP", AND MEASURING IT TAUGHT THAT THE HARD
        // WAY: run in a background Editor, this job's per-tick MAXIMUM tripled under a change that can
        // only ever skip work, because an unfocused Unity is throttled and the max then measures the
        // OS scheduler rather than the job. The mean stayed put, which is the tell.
        //
        // These two are a function of the level, the seed and the tick alone, so two builds are
        // comparable whatever the machine was doing. [0] counts cells ENTERED (survivors of the two
        // skips), [1] counts closest-point solves, which is where the time actually goes. One
        // Interlocked.Add per shape rather than per test, so the counting cannot distort what it
        // measures.

        /// <summary> Deterministic work tally: [0] cells entered, [1] triangle solves, [2] shapes
        /// that survived the four guards, [3] CAS retries lost to contention. The last two exist
        /// because the first two could not explain the milliseconds: a tick doing 7686 cell visits
        /// took 22 ms, which is 2.8 us a cell and cannot be arithmetic. What they separate is
        /// SCHEDULING (many dead indices) from CONTENTION (many shapes fighting over 576 cells). </summary>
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

            // Fetched unconditionally, because the two sides of the box need it for different reasons
            // and only one of them is optional - see the branch below.
            //
            // AN EMPTY SLICE MUST DISABLE BOTH, not run them. RefineByTriangles answers "distance to
            // the nearest triangle", and a soup with no triangles is infinitely far from everything -
            // so a collider whose id resolves to nothing here would be erased from the field entirely
            // rather than merely measured coarsely. The box is the fallback, and the box is never
            // wrong in the dangerous direction.
            var triangles = CompositeShapes.GetSlice(colliderId);
            var hasTriangles = triangles.Length > 0;
            math.sincos(rotation, out var sin, out var cos);

            // THE SAME TRIANGLES, ONCE PER SHAPE INSTEAD OF ONCE PER CELL. The soup is authored in the
            // collider's LOCAL space and every cell that consults it needs it in world space, so the
            // walk below used to call LocalToGlobalFast per (cell, triangle) - transforming three
            // points each time, for a shape whose transform does not change across its own footprint.
            // A 32-gon outline is 64 triangles and an ordinary collider covers a handful of cells, so
            // that is several hundred transforms per shape to produce sixty-four distinct results.
            //
            // Nothing about the answer changes. A stack buffer big enough for the built-in catalogue
            // holds them; a soup larger than it falls back to the old path rather than growing, since
            // a level-authored composite shape has no bound and a job has no allocator.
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

                // A CELL THIS SHAPE CANNOT IMPROVE IS A CELL IT MUST NOT PAY FOR, and until now every
                // shape paid for all of them. The grid is an atomic MIN, so the only thing a shape can
                // do to a cell is lower it; a shape whose own answer is already the larger one changes
                // nothing, and the work to find that out was the triangle walk.
                //
                // Two skips, cheapest first. Both are exact - neither drops a write the old code made.
                var current = SkipSettledCells ? ReadCell(cellIndex) : int.MaxValue;

                // At the floor already (encoded 0 IS clearance -InfluenceRadius, see EncodeClearance),
                // so nothing can lower it and not even the box distance is worth computing.
                if (current == 0) continue;

                var point = ReflexMath.UvToWorld(ReflexMath.CellCentreUv(cell, Resolution), CameraTransform);

                var distance = ReflexMath.SignedBoxDistance(point, centre, halfExtents, rotation);
                if (distance >= InfluenceRadius) continue;

                // The box CONTAINS the shape, so its distance is a lower bound on whatever the
                // triangles would refine it to - both outside (the refinement only ever grows it) and
                // inside (InsideBoxDistance returns either this same depth or a positive hole
                // distance). A lower bound that already loses to what is stored can never win.
                //
                // NOT BIT-EXACT, and the difference is worth naming rather than claiming otherwise:
                // EncodeClearance stores `clearance + InfluenceRadius`, so decoding it back is a
                // float32 round trip and the comparison is against a value that can be a ULP off.
                // Physically that is nothing - it is a distance field in world units - but the run is
                // chaotic, so two builds either side of this land on different trace fingerprints.
                if (SkipSettledCells
                    && distance >= ReflexMath.DecodeClearance(current, InfluenceRadius)) continue;

                // THE TWO SIDES OF THE BOX ASK DIFFERENT QUESTIONS, AND ONLY ONE OF THEM IS OPTIONAL.
                //
                // Outside, the box is merely PESSIMISTIC - it reports a sliced shape as nearer than it
                // is, which costs the bot some room and never costs it a life. That is a refinement,
                // it stays behind UseTriangleDistance, and it is off by default because it is where
                // nearly all the cost is: every cell within the influence radius of every collider,
                // walking a soup that reaches 64 triangles for a 32-gon outline. Measured on
                // weathergirl at 28 ms in the worst tick and 4 ms on average, against 1 ms without.
                //
                // Inside, the box is WRONG, and a hollow collider turns that into a catastrophe.
                // weathergirl frames its whole stage with a 148x90 "Custom 4-gon Outline" - a border
                // filling 45% of its own bounding box - so every cell of the room inside it read as
                // several units DEEP in a lethal object. The field saturated onto its floor across the
                // entire screen, every cell tied, and the bot stood still inside a phantom while the
                // real triangles never touched it. So this half is never optional. It is also the
                // cheap half: it asks "am I in the shape at all" and stops at the first triangle that
                // contains the point, which for a filled shape is the first one tested.
                //
                // Zero back means yes, and the box's own depth stands - the triangle metric has no
                // depth to offer, and flattening the interior to zero would undo section 9.3. Anything
                // positive means the point is in a HOLE, and that distance is the truth.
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

        // The world AABB of the collider's own rotated box, grown by the influence radius, mapped into
        // this slot's uv and taken as a cell rectangle. Four corners rather than two, because a
        // rotated CAMERA turns a world-aligned box into a rotated quad in uv - taking the min and max
        // of two corners would clip a shape's footprint on the diagonal.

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

            // THE GRID IS THE ONLY BOUND, and a per-shape cap on top of it was a real bug rather than
            // a saving. A cap trimmed a screen-filling collider to its middle columns and left the
            // outer ones holding the "clear" value they were initialized with - so the bot sat inside
            // a lethal object, in the part of it the rasterizer had been told not to look at, and
            // nothing anywhere reported a thing. Cost is bounded by shrinking the GRID instead, which
            // makes every shape cheaper without making any of them wrong.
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
                // THE WALK IS ONLY CHEAP WHEN A TRIANGLE CONTAINS THE POINT, and the case that made
                // this job spike is the one where none does. A HOLLOW collider - weathergirl frames
                // its whole stage with a 148x90 outline filling 45% of its own box - leaves every cell
                // of the room inside it uncontained, so each of them walked the entire soup at full
                // price: hundreds of cells times sixty-four closest-point solves, measured at 30 to
                // 66 ms in a tick against under 2 ms of average.
                //
                // A box test is four compares and it rejects exactly the triangles that cannot win.
                // Nothing about the answer changes - the bound is the true distance to the triangle's
                // own bounding box, which no point of the triangle can beat.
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

        // Lock-free min over a shared cell. The encoding is what makes it one CompareExchange rather
        // than a lock: over non-negative floats the signed int order IS the float order, and
        // ReflexMath.EncodeClearance folds every value that is not a positive float onto +0 - see its own
        // note for why the sign bit is the whole trap. Interlocked inside a job is already this
        // folder's established pattern (CollisionCircleShapeJob's hit counter).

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