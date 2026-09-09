using BH.Core.Models.States;
using BH.GamePlayer.Bots.Reflex;
using BH.GamePlayer.Bots.Reflex.Jobs;
using BH.GamePlayer.Bots.Reflex.Models;
using BH.GamePlayer.Jobs;
using BH.GamePlayer.Models;
using BH.GamePlayer.Utils;
using BH.SDK.Models.Primitives;
using BH.Shared.Collections;
using BH.SDK.Transforms;
using NUnit.Framework;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace BH.GamePlayer.Tests
{
    // The two grid jobs, driven off the same array fixture ShapeCollisionRangeTests uses - the jobs
    // read arrays, not a LevelState, so nothing here has to build a level.
    //
    // The fixture is a 9x9 grid over an 18x18 camera at the origin, so one cell is exactly 2 world
    // units and cell (4,4) sits on the origin. An influence radius of 4 then reaches exactly two
    // cells out from a collider standing at the centre, which makes every expected number below one
    // that can be read off by hand.

    /// <summary>
    /// <see cref="RasterizeClearanceGridJob"/> and <see cref="CollapseClearanceWindowJob"/>: what one
    /// slot's grid holds, and what a window of them folds into.
    /// </summary>
    public class ClearanceGridTests
    {
        private const int Size = 9;
        private const float CameraExtent = 18f;
        private const float Influence = 4f;

        private static readonly int2 Resolution = new(Size, Size);
        private static readonly ShapeId Collider = ShapeId.Square.Fill;

        private static RectTransform2D Camera(float2 position = default, float rotation = 0f)
        {
            var camera = RectTransform2D.Default;
            camera.position = position;
            camera.size = new float2(CameraExtent, CameraExtent);
            camera.rotation = rotation;
            camera.scale = new float2(1f, 1f);
            camera.pivot = new float2(0.5f, 0.5f);
            return camera;
        }

        /// <summary> A 2x2 box, so its half extents are exactly one world unit. </summary>
        private static RectTransform2D Box(float2 position, float rotation = 0f)
            => new(position, rotation, new float2(2f, 2f), new float2(1f, 1f));

        private static int Index(int x, int y) => ReflexMath.CellIndex(new int2(x, y), Resolution);

        // The rasterizer's tally is diagnostics and nothing here reads it, but Unity's safety system
        // does not know that: every NativeContainer field must be constructed before a job is
        // scheduled (leaving it default fails to SCHEDULE rather than to assert), and Temp memory is
        // rejected outright for a scheduled job. So the fixture owns ONE buffer and hands it to every
        // rasterizer it builds. Allocating one per call - as this did, with TempJob and no Dispose -
        // leaves the allocation alive past the four frames Unity allows a TempJob one, which is a
        // "JobTempAlloc has allocations that are more than the maximum lifespan of 4 frames old"
        // exception during the run and a "Leak Detected : TempJob allocates N" warning at the next
        // domain reload. N was exactly the number of Rasterizer calls a full run makes: 34.
        //
        // Persistent rather than TempJob because a buffer that lives for a whole test IS what TempJob
        // forbids; the four-frame rule does not apply to it, and TearDown is what frees it.
        private static NativeArray<long> _work;

        [SetUp]
        public void SetUp() => _work = new NativeArray<long>(4, Allocator.Persistent);

        [TearDown]
        public void TearDown() => _work.Dispose();

        #region Rasterizing

        private sealed class Shapes
        {
            public NativeArray<int> ShapeIndex2Index;
            public NativeArray<ShapeId> ColliderIds;
            public NativeArray<bool> GlobalActiveMasks;
            public NativeArray<RectTransform2D> GlobalTransforms;
            public NativeListedHashMap<ShapeId, TriangleShapeState> CompositeShapes;

            /// <summary> Temp is enough for everything driven by calling Execute directly; the one
            /// test that really SCHEDULES needs TempJob, which the job system enforces. </summary>
            public static Shapes Of(int count, Allocator allocator = Allocator.Temp)
            {
                var shapes = new Shapes
                {
                    ShapeIndex2Index = new NativeArray<int>(count, allocator),
                    ColliderIds = new NativeArray<ShapeId>(count, allocator),
                    GlobalActiveMasks = new NativeArray<bool>(count, allocator),
                    GlobalTransforms = new NativeArray<RectTransform2D>(count, allocator),
                    CompositeShapes =
                        new NativeListedHashMap<ShapeId, TriangleShapeState>(4, 8, allocator),
                };

                for (var i = 0; i < count; i++)
                {
                    shapes.ShapeIndex2Index[i] = i;
                    shapes.ColliderIds[i] = Collider;
                    shapes.GlobalActiveMasks[i] = true;
                    shapes.GlobalTransforms[i] = Box(new float2(1000f, 1000f));
                }

                // A unit square in local space, so the triangle refinement has something real to
                // measure against the box the default metric uses.
                shapes.CompositeShapes.AddRange(Collider, new[]
                {
                    new TriangleShapeState(-0.5f, -0.5f, 0.5f, -0.5f, 0.5f, 0.5f),
                    new TriangleShapeState(-0.5f, -0.5f, 0.5f, 0.5f, -0.5f, 0.5f),
                }, 2);

                return shapes;
            }

            public void Dispose()
            {
                ShapeIndex2Index.Dispose();
                ColliderIds.Dispose();
                GlobalActiveMasks.Dispose();
                GlobalTransforms.Dispose();
                CompositeShapes.Dispose();
            }
        }

        private static NativeArray<int> NewGrid()
        {
            var cells = new NativeArray<int>(Size * Size, Allocator.Temp);
            var clear = ReflexMath.EncodeClearance(Influence, Influence);
            for (var i = 0; i < cells.Length; i++) cells[i] = clear;
            return cells;
        }

        private static RasterizeClearanceGridJob Rasterizer(Shapes shapes, NativeArray<int> cells,
            RectTransform2D camera, bool useTriangles = false)
            => new()
            {
                Work = _work,
                ShapeSpace = new ShapeIndexSpace(shapes.ColliderIds.Length, shapes.ColliderIds.Length,
                    shapes.ColliderIds.Length),
                ShapeIndex2Index = shapes.ShapeIndex2Index,
                ColliderIds = shapes.ColliderIds,
                GlobalActiveMasks = shapes.GlobalActiveMasks,
                GlobalTransforms = shapes.GlobalTransforms,
                CompositeShapes = shapes.CompositeShapes,
                CameraTransform = camera,
                Resolution = Resolution,
                SlotBase = 0,
                InfluenceRadius = Influence,
                UseTriangleDistance = useTriangles,
                Cells = cells,
            };

        private static void RunSerial(RasterizeClearanceGridJob job, int count)
        {
            for (var i = 0; i < count; i++) job.Execute(i);
        }

        private static float Clearance(NativeArray<int> cells, int x, int y)
            => ReflexMath.DecodeClearance(cells[Index(x, y)], Influence);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Rasterize_OneBox_WritesTheBoxDistanceIntoEveryCellItReaches()
        {
            var shapes = Shapes.Of(1);
            var cells = NewGrid();
            try
            {
                shapes.GlobalTransforms[0] = Box(float2.zero);
                RunSerial(Rasterizer(shapes, cells, Camera()), 1);

                Assert.AreEqual(-1f, Clearance(cells, 4, 4), 0.001f,
                    "the cell the box stands on is INSIDE it, one unit deep");
                Assert.AreEqual(1f, Clearance(cells, 5, 4), 0.001f, "two units out, one unit of box");
                Assert.AreEqual(3f, Clearance(cells, 6, 4), 0.001f, "four units out");
                Assert.AreEqual(Influence, Clearance(cells, 7, 4), 0.001f, "past the influence radius");
            }
            finally
            {
                cells.Dispose();
                shapes.Dispose();
            }
        }

        // The two failures the first shipped version had on a real level, each pinned by the case that
        // produced it. Both were silent: nothing logged, nothing on screen, the bot simply played
        // badly in a way that looked like bad tuning.

        /// <summary> A collider larger than the grid must be reported WHOLE. A per-shape footprint cap
        /// used to trim it to its middle columns and leave the rest holding the "clear" value they
        /// were initialized with - so the bot sat inside a lethal object, in the part of it the
        /// rasterizer had been told not to look at. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Rasterize_ColliderLargerThanTheGrid_LeavesNoCellReadingClear()
        {
            var shapes = Shapes.Of(1);
            var cells = NewGrid();
            try
            {
                // Twice the camera in both axes, so every cell is deep inside it.
                shapes.GlobalTransforms[0] = new RectTransform2D(float2.zero, 0f,
                    new float2(CameraExtent * 2f, CameraExtent * 2f), new float2(1f, 1f));

                RunSerial(Rasterizer(shapes, cells, Camera()), 1);

                for (var y = 0; y < Size; y++)
                for (var x = 0; x < Size; x++)
                    Assert.Less(Clearance(cells, x, y), 0f,
                        $"cell ({x},{y}) is inside a screen-filling collider and must not read as clear");
            }
            finally
            {
                cells.Dispose();
                shapes.Dispose();
            }
        }

        /// <summary> And inside such a collider the field has to have a GRADIENT, or the argmax has
        /// nothing to climb and the bot stands still in what is killing it. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Rasterize_InsideABigCollider_PointsAtTheNearestWayOut()
        {
            var shapes = Shapes.Of(1);
            var cells = NewGrid();
            try
            {
                // Spans the whole grid horizontally, four units tall, centred - so the way out is up
                // or down, and the field has to say so.
                shapes.GlobalTransforms[0] = new RectTransform2D(float2.zero, 0f,
                    new float2(CameraExtent * 2f, 4f), new float2(1f, 1f));

                RunSerial(Rasterizer(shapes, cells, Camera()), 1);

                var centre = Clearance(cells, 4, 4);
                var towardsEdge = Clearance(cells, 4, 5);

                Assert.Less(centre, 0f);
                Assert.Greater(towardsEdge, centre,
                    "moving towards the collider's edge has to read better than staying in its middle");
            }
            finally
            {
                cells.Dispose();
                shapes.Dispose();
            }
        }

        /// <summary> The partition trap, and the reason it is worth a test of its own: a pass that
        /// loops a plain count sees the opaque pool only, and a bot blind to transparent objects walks
        /// straight into them with nothing on screen or in a log to explain it. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Rasterize_RespectsTheShapePartition()
        {
            var shapes = Shapes.Of(4);
            var cells = NewGrid();
            try
            {
                // Slot 0 opaque and live, slots 1-2 the gap between the pools, slot 3 transparent.
                var space = new ShapeIndexSpace(1, 3, 4);

                shapes.GlobalTransforms[0] = Box(new float2(-6f, 0f)); // cell (1,4)
                shapes.GlobalTransforms[2] = Box(new float2(0f, 0f)); // cell (4,4), dead slot
                shapes.GlobalTransforms[3] = Box(new float2(6f, 0f)); // cell (7,4)

                var job = Rasterizer(shapes, cells, Camera());
                job.ShapeSpace = space;
                RunSerial(job, space.ScheduleCount);

                Assert.AreEqual(-1f, Clearance(cells, 1, 4), 0.001f, "the opaque shape must be seen");
                Assert.AreEqual(-1f, Clearance(cells, 7, 4), 0.001f,
                    "the TRANSPARENT shape must be seen too");
                Assert.AreEqual(Influence, Clearance(cells, 4, 4), 0.001f,
                    "a slot between the two pools is not an object");
            }
            finally
            {
                cells.Dispose();
                shapes.Dispose();
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Rasterize_InactiveObject_IsIgnored()
        {
            var shapes = Shapes.Of(1);
            var cells = NewGrid();
            try
            {
                shapes.GlobalTransforms[0] = Box(float2.zero);
                shapes.GlobalActiveMasks[0] = false;
                RunSerial(Rasterizer(shapes, cells, Camera()), 1);

                Assert.AreEqual(Influence, Clearance(cells, 4, 4), 0.001f);
            }
            finally
            {
                cells.Dispose();
                shapes.Dispose();
            }
        }

        /// <summary> A shape with a Null collider is decoration - drawn, never hit - so it must not
        /// make the bot flinch. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Rasterize_NullCollider_IsIgnored()
        {
            var shapes = Shapes.Of(1);
            var cells = NewGrid();
            try
            {
                shapes.GlobalTransforms[0] = Box(float2.zero);
                shapes.ColliderIds[0] = ShapeId.Null;
                RunSerial(Rasterizer(shapes, cells, Camera()), 1);

                Assert.AreEqual(Influence, Clearance(cells, 4, 4), 0.001f);
            }
            finally
            {
                cells.Dispose();
                shapes.Dispose();
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Rasterize_OverlappingShapes_KeepTheNearest()
        {
            var shapes = Shapes.Of(2);
            var cells = NewGrid();
            try
            {
                shapes.GlobalTransforms[0] = Box(new float2(-2f, 0f)); // cell (3,4)
                shapes.GlobalTransforms[1] = Box(new float2(2f, 0f)); // cell (5,4)
                RunSerial(Rasterizer(shapes, cells, Camera()), 2);

                // The origin is one unit clear of both, and the answer is a min rather than a sum.
                Assert.AreEqual(1f, Clearance(cells, 4, 4), 0.001f);
            }
            finally
            {
                cells.Dispose();
                shapes.Dispose();
            }
        }

        /// <summary> The refinement may only ever make a cell LOOK CLEARER, never tighter: the box
        /// contains the shape, so the box distance is a lower bound by construction. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Rasterize_TriangleRefinement_NeverReportsLessThanTheBox()
        {
            var shapes = Shapes.Of(1);
            var boxOnly = NewGrid();
            var refined = NewGrid();
            try
            {
                shapes.GlobalTransforms[0] = Box(float2.zero, 0.6f);

                RunSerial(Rasterizer(shapes, boxOnly, Camera()), 1);
                RunSerial(Rasterizer(shapes, refined, Camera(), useTriangles: true), 1);

                for (var i = 0; i < boxOnly.Length; i++)
                    Assert.GreaterOrEqual(ReflexMath.DecodeClearance(refined[i], Influence),
                        ReflexMath.DecodeClearance(boxOnly[i], Influence) - 0.001f, $"cell {i}");
            }
            finally
            {
                refined.Dispose();
                boxOnly.Dispose();
                shapes.Dispose();
            }
        }

        // COMPARED IN WORLD UNITS, NOT AS BITS, and that is not a loosening - it is the difference
        // between the two things this could be asserting. What it is FOR is that no update is lost
        // under contention, and a lost update is a whole cell's worth of clearance, not a ULP.
        //
        // Bit equality stopped being available the moment the job was Burst-compiled: `Schedule` runs
        // the compiled version and `RunSerial` calls Execute directly, which does not, so the two
        // sides are Burst-with-FloatMode.Fast against managed IEEE. They disagreed by exactly one
        // ULP (1082130433 against 1082130432) - reassociation, doing what it was asked to do.

        /// <summary> The lock-free min, run for real. Many shapes crowding the same cells is the case
        /// where a lost update would show, and a serial pass over the same data is the reference. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Rasterize_InParallel_MatchesTheSerialAnswer()
        {
            const int count = 512;

            var shapes = Shapes.Of(count, Allocator.TempJob);
            var parallel = new NativeArray<int>(Size * Size, Allocator.TempJob);
            var serial = new NativeArray<int>(Size * Size, Allocator.TempJob);
            try
            {
                var clear = ReflexMath.EncodeClearance(Influence, Influence);
                for (var i = 0; i < serial.Length; i++) serial[i] = clear;
                for (var i = 0; i < parallel.Length; i++) parallel[i] = clear;

                // Every shape lands somewhere across the middle of the frame, so their footprints
                // overlap heavily and the same cell is written by dozens of them.
                for (var i = 0; i < count; i++)
                {
                    var t = i / (float)count;
                    shapes.GlobalTransforms[i] = Box(new float2(
                        math.lerp(-7f, 7f, t),
                        math.lerp(-7f, 7f, (i * 7 % count) / (float)count)));
                }

                RunSerial(Rasterizer(shapes, serial, Camera()), count);
                Rasterizer(shapes, parallel, Camera()).Schedule(count, 8).Complete();

                for (var i = 0; i < serial.Length; i++)
                    Assert.AreEqual(ReflexMath.DecodeClearance(serial[i], Influence),
                        ReflexMath.DecodeClearance(parallel[i], Influence), 1e-3f, $"cell {i}");
            }
            finally
            {
                serial.Dispose();
                parallel.Dispose();
                shapes.Dispose();
            }
        }

        #endregion

        #region Collapsing

        private sealed class Window
        {
            public NativeArray<int> Ring;
            public NativeArray<ReflexSlotMap> Slots;
            public NativeArray<float> Collapsed;
            public NativeArray<int> FirstHit;
            public int SlotCount;

            public void Dispose()
            {
                Ring.Dispose();
                Slots.Dispose();
                Collapsed.Dispose();
                FirstHit.Dispose();
            }
        }

        /// <summary> A window of <paramref name="cameras"/> slots, each rasterized against its own
        /// camera from the same set of shapes - which is exactly what the ring does. </summary>
        private static Window MakeWindow(Shapes shapes, RectTransform2D[] cameras, float decaySeconds,
            float secondsPerSlot)
        {
            var cells = Size * Size;
            var window = new Window
            {
                Ring = new NativeArray<int>(cells * cameras.Length, Allocator.Temp),
                Slots = new NativeArray<ReflexSlotMap>(cameras.Length, Allocator.Temp),
                Collapsed = new NativeArray<float>(cells, Allocator.Temp),
                FirstHit = new NativeArray<int>(cells, Allocator.Temp),
                SlotCount = cameras.Length,
            };

            var clear = ReflexMath.EncodeClearance(Influence, Influence);
            for (var i = 0; i < window.Ring.Length; i++) window.Ring[i] = clear;

            for (var slot = 0; slot < cameras.Length; slot++)
            {
                var job = Rasterizer(shapes, window.Ring, cameras[slot]);
                job.SlotBase = slot * cells;
                RunSerial(job, shapes.ColliderIds.Length);

                ReflexMath.ComposeSlotMap(cameras[0], cameras[slot], out var m, out var t);
                var slack = ReflexMath.SlotSlack(slot * secondsPerSlot, decaySeconds, Influence);
                window.Slots[slot] = new ReflexSlotMap(slot * cells, m, t, cameras[slot].FullSize, slack);
            }

            return window;
        }

        private static void Collapse(Window window, float edgeWeight = 0f, float avatarRadius = 0f)
        {
            var job = new CollapseClearanceWindowJob
            {
                Ring = window.Ring,
                Slots = window.Slots,
                SlotCount = window.SlotCount,
                Resolution = Resolution,
                AvatarRadius = avatarRadius,
                EdgeWeight = edgeWeight,
                InfluenceRadius = Influence,
                Collapsed = window.Collapsed,
                FirstHit = window.FirstHit,
            };

            for (var index = 0; index < window.Collapsed.Length; index++) job.Execute(index);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Collapse_OneSlot_IsThatSlot()
        {
            var shapes = Shapes.Of(1);
            try
            {
                shapes.GlobalTransforms[0] = Box(float2.zero);
                var window = MakeWindow(shapes, new[] { Camera() }, 0.25f, 0.02f);
                try
                {
                    Collapse(window);

                    Assert.AreEqual(-1f, window.Collapsed[Index(4, 4)], 0.001f);
                    Assert.AreEqual(1f, window.Collapsed[Index(5, 4)], 0.001f);
                    Assert.AreEqual(Influence, window.Collapsed[Index(7, 4)], 0.001f);
                }
                finally
                {
                    window.Dispose();
                }
            }
            finally
            {
                shapes.Dispose();
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Collapse_AvatarRadius_ComesOffEveryClearance()
        {
            var shapes = Shapes.Of(1);
            try
            {
                shapes.GlobalTransforms[0] = Box(float2.zero);
                var window = MakeWindow(shapes, new[] { Camera() }, 0.25f, 0.02f);
                try
                {
                    Collapse(window, avatarRadius: 0.5f);
                    Assert.AreEqual(0.5f, window.Collapsed[Index(5, 4)], 0.001f);
                }
                finally
                {
                    window.Dispose();
                }
            }
            finally
            {
                shapes.Dispose();
            }
        }

        /// <summary> The whole point of the decay: a collider the bot would only reach at the far end
        /// of the horizon is forgiven, while the same collider one slot away is not. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Collapse_FarDangerIsForgiven_NearDangerIsNot()
        {
            var shapes = Shapes.Of(1);
            try
            {
                // The box only enters the frame on the last slot - it sits far off screen otherwise.
                shapes.GlobalTransforms[0] = Box(float2.zero);

                var near = new[] { Camera(), Camera() };
                var far = new[] { Camera(), Camera(), Camera(), Camera(), Camera() };

                var nearWindow = MakeWindow(shapes, near, 0.05f, 0.02f);
                var farWindow = MakeWindow(shapes, far, 0.05f, 0.2f);
                try
                {
                    Collapse(nearWindow);
                    Collapse(farWindow);

                    // Both windows contain the same danger; the far one's later slots are forgiven,
                    // but slot 0 is never decayed, so the cell the box stands on stays lethal in both.
                    // Slot 0 is never decayed, so the cell the box stands on stays lethal in both -
                    // and Forgive may lift it at most to touching, never into clearance.
                    Assert.AreEqual(-1f, nearWindow.Collapsed[Index(4, 4)], 0.001f);
                    Assert.LessOrEqual(farWindow.Collapsed[Index(4, 4)], 0f);

                    Assert.Greater(ReflexMath.SlotSlack(4 * 0.2f, 0.05f, Influence),
                        ReflexMath.SlotSlack(1 * 0.02f, 0.05f, Influence),
                        "a slot further ahead has to be forgiven more");
                }
                finally
                {
                    farWindow.Dispose();
                    nearWindow.Dispose();
                }
            }
            finally
            {
                shapes.Dispose();
            }
        }

        /// <summary> The affine slot map, end to end: with the camera panning across the window, a cell
        /// still resolves to the same WORLD point in every slot, so a static collider reads the same
        /// distance throughout instead of smearing across the grid. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Collapse_MovingCamera_StillSamplesTheSameWorldPoint()
        {
            var shapes = Shapes.Of(1);
            try
            {
                shapes.GlobalTransforms[0] = Box(float2.zero);

                var cameras = new[]
                {
                    Camera(),
                    Camera(new float2(2f, 0f)),
                    Camera(new float2(4f, 1f), 0.3f),
                };

                var window = MakeWindow(shapes, cameras, 100f, 0.001f);
                try
                {
                    Collapse(window);

                    // Cell (4,4) of the head slot is the world origin, which the box stands on in
                    // every slot however the camera moved.
                    Assert.AreEqual(-1f, window.Collapsed[Index(4, 4)], 0.05f);

                    // And a cell two units to its right is still one unit clear of the same box.
                    Assert.AreEqual(1f, window.Collapsed[Index(5, 4)], 0.35f);
                }
                finally
                {
                    window.Dispose();
                }
            }
            finally
            {
                shapes.Dispose();
            }
        }

        // The edge weight interpolates towards "no constraint", it does not scale the distance. The
        // two read the same at 1 and differ everywhere else, and scaling is silently catastrophic at
        // 0: the term collapses to a constant -AvatarRadius, so every cell in the level reads as bad
        // as standing on a bullet and the bot has nowhere it prefers to be.
        //
        // And whatever it is set to, it only ever governs the INSIDE. The pair below is the whole
        // asymmetry: the weight decides how much a nearby border bothers the bot, and decides nothing
        // at all about a cell the camera will have left, because that cell is somewhere the avatar is
        // clamped out of rather than somewhere it would rather not be.

        /// <summary> Weight 0 means a border the bot is INSIDE is not a consideration. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Collapse_EdgeWeightZero_LeavesTheBorderOutOfTheAnswer()
        {
            var shapes = Shapes.Of(1);
            try
            {
                shapes.GlobalTransforms[0] = Box(new float2(1000f, 1000f));

                var window = MakeWindow(shapes, new[] { Camera() }, 100f, 0.001f);
                try
                {
                    Collapse(window, edgeWeight: 0f, avatarRadius: 0.5f);

                    // Cell (0,4) sits one world unit in from the left edge - half of it once the
                    // avatar's own radius is taken off - and weight 1 would report exactly that. With
                    // the border ignored it reads as saturated instead: the obstacle term's own cap,
                    // which still carries the radius like every other clearance.
                    Assert.AreEqual(Influence - 0.5f, window.Collapsed[Index(0, 4)], 0.001f);
                    Assert.AreEqual(Influence - 0.5f, window.Collapsed[Index(4, 4)], 0.001f);
                }
                finally
                {
                    window.Dispose();
                }
            }
            finally
            {
                shapes.Dispose();
            }
        }

        /// <summary> But no weight excuses LEAVING the frame. The camera pans 30 units in one slot,
        /// so the cell the bot is standing on is far behind it - and it read as fully saturated room
        /// until the weight stopped being allowed to flip the sign. That is the whole of "the bot
        /// cannot see the camera moving": the future border was resolved per slot, correctly, and then
        /// interpolated away.
        ///
        /// The number it lands on is the FLOOR rather than the 21.5 units it really is: outside is
        /// outside, and letting the magnitude through let one slot's border swamp every obstacle in
        /// the window. See ReflexMath.EdgeClearance. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Collapse_EdgeWeightZero_StillCountsLeavingTheFrame()
        {
            var shapes = Shapes.Of(1);
            try
            {
                shapes.GlobalTransforms[0] = Box(new float2(1000f, 1000f));

                var window = MakeWindow(shapes, new[] { Camera(), Camera(new float2(30f, 0f)) },
                    100f, 0.001f);
                try
                {
                    Collapse(window, edgeWeight: 0f, avatarRadius: 0.5f);

                    // 30 across, an 18-wide camera, so the origin ends up 21 units outside it - and
                    // reads as exactly one influence radius out, the floor swallowing both the 21
                    // units and the avatar's own radius.
                    Assert.AreEqual(-Influence, window.Collapsed[Index(4, 4)], 0.01f);
                }
                finally
                {
                    window.Dispose();
                }
            }
            finally
            {
                shapes.Dispose();
            }
        }

        /// <summary> A cell that stays in frame the whole window is untouched by any of this - which
        /// is what makes the constraint a reason to MOVE ALONG with the camera rather than a reason
        /// to despair. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Collapse_CellTheCameraKeeps_IsUnaffectedByThePan()
        {
            var shapes = Shapes.Of(1);
            try
            {
                shapes.GlobalTransforms[0] = Box(new float2(1000f, 1000f));

                // Panning by 4 keeps the right-hand column of the first frame inside the second.
                var window = MakeWindow(shapes, new[] { Camera(), Camera(new float2(4f, 0f)) },
                    100f, 0.001f);
                try
                {
                    Collapse(window, edgeWeight: 0f, avatarRadius: 0.5f);

                    Assert.AreEqual(Influence - 0.5f, window.Collapsed[Index(6, 4)], 0.001f,
                        "a cell the camera keeps hold of is not a cell it swept over");
                    Assert.Less(window.Collapsed[Index(0, 4)], 0f,
                        "while the one it leaves behind is");
                }
                finally
                {
                    window.Dispose();
                }
            }
            finally
            {
                shapes.Dispose();
            }
        }

        /// <summary> And weight 1 is the other end: the border is exactly as bad as being inside a
        /// collider that far in. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Collapse_EdgeWeightOne_MeasuresTheBorderAtFullStrength()
        {
            var shapes = Shapes.Of(1);
            try
            {
                shapes.GlobalTransforms[0] = Box(new float2(1000f, 1000f));

                var window = MakeWindow(shapes, new[] { Camera() }, 100f, 0.001f);
                try
                {
                    Collapse(window, edgeWeight: 1f);

                    // Cell (0,4) sits one cell in from the left edge, i.e. one world unit.
                    Assert.AreEqual(1f, window.Collapsed[Index(0, 4)], 0.001f);
                    // The centre is half the camera away from the nearest edge.
                    Assert.AreEqual(math.min(Influence, CameraExtent * 0.5f),
                        window.Collapsed[Index(4, 4)], 0.001f);
                }
                finally
                {
                    window.Dispose();
                }
            }
            finally
            {
                shapes.Dispose();
            }
        }

        /// <summary> Leaving the frame is a negative EDGE, never a hit. Being pushed off screen is not
        /// damage, and letting it fire FirstHit would make the bot flee the border like a bullet. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Collapse_CellLeavingTheFrame_IsAnEdge_NotAHit()
        {
            var shapes = Shapes.Of(1);
            try
            {
                // Nothing lethal anywhere - the only thing that changes is where the camera looks.
                shapes.GlobalTransforms[0] = Box(new float2(1000f, 1000f));

                var cameras = new[] { Camera(), Camera(new float2(30f, 0f)) };
                var window = MakeWindow(shapes, cameras, 100f, 0.001f);
                try
                {
                    Collapse(window, edgeWeight: 1f);

                    var index = Index(4, 4);
                    Assert.Less(window.Collapsed[index], 0f,
                        "the cell is off screen in the second slot, which the edge term must say");
                    Assert.AreEqual(int.MaxValue, window.FirstHit[index],
                        "leaving the frame is not being hit");
                }
                finally
                {
                    window.Dispose();
                }
            }
            finally
            {
                shapes.Dispose();
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Collapse_RecordsWhenACellFirstBecomesLethal()
        {
            var shapes = Shapes.Of(1);
            try
            {
                shapes.GlobalTransforms[0] = Box(float2.zero);

                // Three identical slots: the cell under the box is lethal from the very first one.
                var window = MakeWindow(shapes, new[] { Camera(), Camera(), Camera() }, 100f, 0.001f);
                try
                {
                    Collapse(window, avatarRadius: 0.5f);

                    Assert.AreEqual(0, window.FirstHit[Index(4, 4)]);
                    Assert.AreEqual(int.MaxValue, window.FirstHit[Index(7, 4)]);
                }
                finally
                {
                    window.Dispose();
                }
            }
            finally
            {
                shapes.Dispose();
            }
        }

        #endregion

        #region The exact narrowphase

        // ProbeExactCollisionJob is the bot's only look at real geometry, and it exists because a grid
        // cell on these levels is fourteen avatar radii across. It reuses the collision job's guard
        // recipe verbatim - IsLive, IsEnabled, GlobalActiveMasks - so the two cannot disagree about
        // what counts as a collider, and these tests are here to keep that true.

        private static void Probe(Shapes shapes, NativeArray<float2> points,
            NativeArray<bool> blocked, float radius = 0.4f)
        {
            var job = new ProbeExactCollisionJob
            {
                Points = points,
                Radius = radius,
                ShapeSpace = new ShapeIndexSpace(shapes.ColliderIds.Length, shapes.ColliderIds.Length,
                    shapes.ColliderIds.Length),
                ShapeIndex2Index = shapes.ShapeIndex2Index,
                CompositeShapes = shapes.CompositeShapes,
                GlobalTransforms = shapes.GlobalTransforms,
                ColliderIds = shapes.ColliderIds,
                GlobalActiveMasks = shapes.GlobalActiveMasks,
                Blocked = blocked,
            };

            for (var i = 0; i < points.Length; i++) job.Execute(i);
        }

        /// <summary> A point inside the box is blocked and one clear of it is not - at a distance the
        /// grid could never resolve, which is the entire point of the pass. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Probe_SeparatesPointsOneRadiusApart()
        {
            var shapes = Shapes.Of(1);
            var points = new NativeArray<float2>(3, Allocator.Temp);
            var blocked = new NativeArray<bool>(3, Allocator.Temp);
            try
            {
                // A 2x2 box at the origin: half extents of one unit.
                shapes.GlobalTransforms[0] = Box(float2.zero);

                points[0] = float2.zero;                 // dead centre
                points[1] = new float2(1.2f, 0f);        // 0.2 out, inside an 0.4 radius
                points[2] = new float2(1.8f, 0f);        // 0.8 out, clear

                Probe(shapes, points, blocked);

                Assert.IsTrue(blocked[0], "the centre of the box is inside it");
                Assert.IsTrue(blocked[1], "and the circle still overlaps 0.2 units out");
                Assert.IsFalse(blocked[2], "but not 0.8 units out");
            }
            finally
            {
                blocked.Dispose();
                points.Dispose();
                shapes.Dispose();
            }
        }

        /// <summary> An inactive object is not a collider, exactly as it is not for the collision pass -
        /// the flag that replaced Visible gates both. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Probe_IgnoresInactiveObjects()
        {
            var shapes = Shapes.Of(1);
            var points = new NativeArray<float2>(1, Allocator.Temp);
            var blocked = new NativeArray<bool>(1, Allocator.Temp);
            try
            {
                shapes.GlobalTransforms[0] = Box(float2.zero);
                shapes.GlobalActiveMasks[0] = false;
                points[0] = float2.zero;

                Probe(shapes, points, blocked);
                Assert.IsFalse(blocked[0]);
            }
            finally
            {
                blocked.Dispose();
                points.Dispose();
                shapes.Dispose();
            }
        }

        /// <summary> A Null collider draws but does not hit, and the probe must agree - an invisible
        /// wall and a harmless telegraph are both ordinary authored content. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Probe_IgnoresANullCollider()
        {
            var shapes = Shapes.Of(1);
            var points = new NativeArray<float2>(1, Allocator.Temp);
            var blocked = new NativeArray<bool>(1, Allocator.Temp);
            try
            {
                shapes.GlobalTransforms[0] = Box(float2.zero);
                shapes.ColliderIds[0] = ShapeId.Null;
                points[0] = float2.zero;

                Probe(shapes, points, blocked);
                Assert.IsFalse(blocked[0]);
            }
            finally
            {
                blocked.Dispose();
                points.Dispose();
                shapes.Dispose();
            }
        }

        /// <summary> The transparent half of the partitioned index space is probed too. Walking the
        /// count instead of the space is the silent failure this pins: it would leave every transparent
        /// object invisible to the check while the collision pass still killed the bot on it. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Probe_SeesTheTransparentRange()
        {
            var shapes = Shapes.Of(4);
            var points = new NativeArray<float2>(2, Allocator.Temp);
            var blocked = new NativeArray<bool>(2, Allocator.Temp);
            try
            {
                var space = new ShapeIndexSpace(1, 3, 4);

                shapes.GlobalTransforms[0] = Box(new float2(-6f, 0f));
                shapes.GlobalTransforms[3] = Box(new float2(6f, 0f));

                var job = new ProbeExactCollisionJob
                {
                    Points = points,
                    Radius = 0.4f,
                    ShapeSpace = space,
                    ShapeIndex2Index = shapes.ShapeIndex2Index,
                    CompositeShapes = shapes.CompositeShapes,
                    GlobalTransforms = shapes.GlobalTransforms,
                    ColliderIds = shapes.ColliderIds,
                    GlobalActiveMasks = shapes.GlobalActiveMasks,
                    Blocked = blocked,
                };

                points[0] = new float2(-6f, 0f);
                points[1] = new float2(6f, 0f);
                job.Execute(0);
                job.Execute(1);

                Assert.IsTrue(blocked[0], "the opaque shape must be seen");
                Assert.IsTrue(blocked[1], "and the TRANSPARENT one too");
            }
            finally
            {
                blocked.Dispose();
                points.Dispose();
                shapes.Dispose();
            }
        }

        /// <summary> Every point answers for itself; nothing leaks between them. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Probe_AnswersEachPointIndependently()
        {
            var shapes = Shapes.Of(1);
            var points = new NativeArray<float2>(8, Allocator.Temp);
            var blocked = new NativeArray<bool>(8, Allocator.Temp);
            try
            {
                shapes.GlobalTransforms[0] = Box(float2.zero);
                for (var i = 0; i < points.Length; i++)
                    points[i] = new float2(i % 2 == 0 ? 0f : 9f, 0f);

                Probe(shapes, points, blocked);

                for (var i = 0; i < points.Length; i++)
                    Assert.AreEqual(i % 2 == 0, blocked[i], $"point {i}");
            }
            finally
            {
                blocked.Dispose();
                points.Dispose();
                shapes.Dispose();
            }
        }

        #endregion

    }
}
