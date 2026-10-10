using System;
using BH.Core;
using BH.Core.Models;
using BH.GamePlayer.Bots.Reflex;
using BH.GamePlayer.Bots.Reflex.Jobs;
using BH.GamePlayer.Bots.Warm.Jobs;
using BH.GamePlayer.Bots.Warm.Models;
using BH.GamePlayer.Models;
using BH.GamePlayer.Providers;
using BH.GamePlayer.Utils;
using BH.SDK;
using BH.SDK.Avatars;
using BH.SDK.Rules;
using BH.SDK.Transforms;
using BH.Shared;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using BH.Shared.Utils;

namespace BH.GamePlayer.Bots.Warm
{
    // The warm bot's whole cost: CALIBRATE (resolve the stride before allocating), SWEEP (a grid per slot),
    // PLAN (backwards DP), TRACE (waypoints), VERIFY (replay). A step machine, since a ref LevelState
    // cannot cross an await; scratch state of its own; memory released after the bake. WARM_BOT.md s3.

    /// <summary> Works a damage-free route out of a whole level, a slice of a frame at a time. </summary>
    public sealed class WarmBake : IDisposable
    {
        private readonly LevelPlayerSettings _playerSettings;
        private readonly WarmRuntimeSettings _settings;
        private readonly WarmBakeContext _context;
        private readonly LevelFrameStateBuilder _builder;

        private LevelFrameState _scratch;

        private NativeArray<int> _grids;
        private NativeArray<float> _costs;
        private NativeArray<WarmSlot> _slots;
        private NativeArray<long> _work;

        private WarmWaypoint[] _waypoints;
        private AvatarMovement[] _checkpoints;

        // NOT READONLY ANY MORE, and that is the whole shape of the calibration phase: the stride is
        // resolved from the level's own geometry rather than authored, and everything sized by it -
        // the grids, the costs, the waypoints - is allocated only once it is known.
        private int _stride;
        private int _slotCount;
        private bool _strideRaised;

        private readonly System.Diagnostics.Stopwatch _clock = new();
        private readonly System.Diagnostics.Stopwatch _slice = new();

        // A window's budget is BAKE time, not wall time: the yields to the loading screen would spend a wall
        // budget before the first hypothesis finished (WARM_BOT.md section 3, "Repair").
        private double _windowWorkMs;

        /// <summary> How many distinct windows the repair pass may work on before the bake keeps
        /// what it has. The per-window budgets bound one stall; this bounds a level made of them. </summary>
        private const int MaxRepairWindows = 64;

        /// <summary> Frames the calibration pass builds before deciding anything. Spread evenly, so
        /// a level that zooms for a chorus is measured on its typical frame rather than its first. </summary>
        private const int CalibrationSamples = 5;

        private WarmPhase _phase = WarmPhase.Calibrate;
        private int _calibrationSample;
        private readonly float2[] _calibrationCameras = new float2[CalibrationSamples];
        private readonly float[] _calibrationSpeeds = new float[CalibrationSamples];
        private int _sweepSlot;
        private int _sweepSample;
        private int _planSlot;
        private int _verifyFrame;

        private double _sweepMs;
        private double _planMs;
        private double _verifyMs;
        private double _repairMs;

        private int _planHits;
        private int _verifiedHits;
        private int _repairPasses;

        // Counted because its absence was invisible: the corpus trace reads the REFLEX bot's dash counter.
        private int _dashes;

        // The replay's own avatar, carried across slices. It is not an AvatarController - that type
        // lives three assemblies up and owns a clock, an emote and a squish spring none of which move
        // the avatar. What it shares with the real one is AvatarMovement, which is the whole point.
        private AvatarMovement _replay;

        // ONE WINDOW AT A TIME, AND EVERY FLIGHT OF IT IS MEASURED. See the repair region's header for
        // why a hit opens a window rather than triggering an immediate re-plan, and why each flight is
        // flown to the window's END rather than abandoned at the first hit.
        private bool _windowOpen;
        private int _windowHitSlot;
        private int _windowFloor;
        private int _windowEnd;
        private int _windowAnchor;
        private int _windowAttempt;
        private int _windowHits;
        private int _windowBestHits = int.MaxValue;
        private int _windowBestAttempt;
        private WarmWaypoint[] _windowBase;
        private WarmWaypoint[] _windowBest;

        // The checkpoints travel with the waypoints: a checkpoint is the replay's state for a particular
        // route, so restoring the best flight's waypoints must restore ITS checkpoints.
        private AvatarMovement[] _windowBaseChecks;
        private AvatarMovement[] _windowBestChecks;
        private AvatarMovement _windowBestExit;
        private int _windowsClosed;

        // Where earlier flights were hit, and the berth this one gives them: several marks, each with its
        // slot, accumulated across a window (one slot-less mark made more hypotheses buy nothing). A PENALTY
        // the size of a hit, not a ban. WARM_BOT.md section 3, "Repair".

        /// <summary> How many hits one window remembers. Small on purpose: the marks exist to make
        /// the next hypothesis a different question, not to describe the level. </summary>
        private const int MaxTaboos = 8;

        /// <summary> How many slots either side of a mark it still applies to. A hit is a moment,
        /// and the plan's own resolution in time is the slot. </summary>
        private const int TabooSlots = 2;

        private readonly float2[] _tabooCentres = new float2[MaxTaboos];
        private readonly int[] _tabooSlots = new int[MaxTaboos];
        private int _tabooCount;
        private float _tabooRadius;

        // Measured once at the end, off the finished waypoints - see MeasureRoute.
        private int _routeStandHits;
        private int _routeCrossHits;

        public WarmBake(LevelPlayerSettings playerSettings, in WarmRuntimeSettings settings,
            in WarmBakeContext context, FrameCapacities capacities)
        {
            _playerSettings = playerSettings;
            _settings = settings;
            _context = context;
            _builder = new LevelFrameStateBuilder(playerSettings);

            _scratch = new LevelFrameState(playerSettings.Resolve(capacities));
            _work = new NativeArray<long>(4, Allocator.Persistent);

            _replay = AvatarMovement.At(context.StartPosition);
            _clock.Start();
        }

        /// <summary> How far the bake has got, in [0, 1]. </summary>
        public float Progress { get; private set; }

        /// <summary> The route, once <see cref="Step"/> has answered false. Null if there was never
        /// anything to plan. </summary>
        public WarmRoute Result { get; private set; }

        /// <summary> Frames between two planning slots, after the memory cap had its say. </summary>
        public int Stride => _stride;

        /// <summary> Planning slots the level was cut into. </summary>
        public int SlotCount => _slotCount;

        // One slice of one frame. Wall clock, because what is protected is the FRAME and the phases cost
        // wildly different amounts per unit (a Build is milliseconds, a plan layer microseconds).

        /// <summary> Advances the bake for up to <paramref name="budgetMs"/> milliseconds. </summary>
        /// <returns> Whether there is more to do. </returns>
        public bool Step(ref LevelState state, double budgetMs)
        {
            if (_phase == WarmPhase.Done) return false;
            if (!_scratch.Initialized || !state.Initialized || _context.FrameDuration <= 0)
            {
                Finish();
                return false;
            }

            _slice.Restart();

            do
            {
                switch (_phase)
                {
                    case WarmPhase.Calibrate:
                        CalibrateSample(ref state);
                        break;
                    case WarmPhase.Sweep:
                        SweepSlot(ref state);
                        break;
                    case WarmPhase.Plan:
                        PlanLayer();
                        break;
                    case WarmPhase.Trace:
                        Trace();
                        break;
                    case WarmPhase.Verify:
                        VerifyFrame(ref state);
                        break;
                    default:
                        Finish();
                        return false;
                }
            } while (_phase != WarmPhase.Done && _slice.Elapsed.TotalMilliseconds < budgetMs);

            // Charged to the window that is open, so its budget is the work it actually cost. See
            // _windowWorkMs for why a wall clock could not answer this.
            if (_windowOpen) _windowWorkMs += _slice.Elapsed.TotalMilliseconds;

            if (_phase != WarmPhase.Done) return true;

            Finish();
            return false;
        }

        public void Dispose()
        {
            _builder?.Dispose();
            _scratch.Dispose();

            if (_grids.IsCreated) _grids.Dispose();
            if (_costs.IsCreated) _costs.Dispose();
            if (_slots.IsCreated) _slots.Dispose();
            if (_work.IsCreated) _work.Dispose();
        }

        #region Calibrate

        // A cell's worth in world units is a property of the LEVEL, so the order is measure, decide the
        // stride, allocate. Five frames and a median: a title card must not be the answer. WARM_BOT.md s3.

        private void CalibrateSample(ref LevelState state)
        {
            var frame = _context.FrameDuration <= 1
                ? FrameRules.MinFrame
                : FrameRules.MinFrame + (int)((long)_calibrationSample * (_context.FrameDuration - 1) /
                                              math.max(CalibrationSamples - 1, 1));

            _clock.Restart();
            var data = new FrameData(FrameUtils.ToTime(frame, _context.Framerate), frame, false, 1f,
                default);

            // WITH THE PLAYER TRACKS, and calibration is the first place that matters: the walk speed
            // the stride is resolved from is the level's own, and a level that halves the avatar's
            // speed for a section needs a stride that can still cross a cell during it.
            _builder.BuildGeometry(ref _scratch, ref state, data, true);
            _sweepMs += _clock.Elapsed.TotalMilliseconds;

            var camera = _scratch.FrameInstances.CameraTransform;
            var player = _scratch.FramePlayerData.Value;

            _calibrationCameras[_calibrationSample] = math.abs(camera.FullSize);
            _calibrationSpeeds[_calibrationSample] = AvatarRules.MoveSpeed *
                                                     AvatarMovement.GetSpeedScale(player.Size, player.Speed);

            _calibrationSample++;
            Progress = 0.02f * _calibrationSample / CalibrationSamples;

            if (_calibrationSample < CalibrationSamples) return;

            Allocate();
        }

        /// <summary> Resolves the stride from what calibration saw and takes the memory the bake
        /// needs. Everything sized by the stride is born here. </summary>
        private void Allocate()
        {
            var cells = _settings.CellCount;

            var cameraSize = Median(_calibrationCameras);
            var walkSpeed = Median(_calibrationSpeeds);
            var cellSize = WarmMath.CellSize(cameraSize, _settings.Resolution);

            var geometry = WarmMath.StrideForCell(cellSize, walkSpeed, _context.Framerate);

            _stride = WarmMath.ResolveStride(_context.FrameDuration, cells,
                _settings.PreferredStride, _settings.MaxMemoryMb, geometry);
            _strideRaised = _stride > math.max(_settings.PreferredStride, 1);
            _slotCount = WarmMath.SlotCount(_context.FrameDuration, _stride);

            if (_slotCount <= 0)
            {
                Finish();
                return;
            }

            _grids = new NativeArray<int>(_slotCount * cells, Allocator.Persistent);
            _costs = new NativeArray<float>(_slotCount * cells, Allocator.Persistent);
            _slots = new NativeArray<WarmSlot>(_slotCount, Allocator.Persistent);

            _waypoints = new WarmWaypoint[_slotCount];
            _checkpoints = new AvatarMovement[_slotCount];

            // Sized by the WIDEST a window can be - the furthest a hypothesis may reach back plus the
            // furthest it may reach forward - so the two snapshots are taken once and never grow.
            var window = math.min(
                _settings.RepairSlotsBeforeMax + _settings.RepairSlotsAfter + 1, _slotCount);
            _windowBase = new WarmWaypoint[window];
            _windowBest = new WarmWaypoint[window];
            _windowBaseChecks = new AvatarMovement[window];
            _windowBestChecks = new AvatarMovement[window];

            _phase = WarmPhase.Sweep;
        }

        /// <summary> The middle sample by area - a camera that zooms for one section must not decide
        /// how the whole level is planned. </summary>
        private static float2 Median(float2[] samples)
        {
            var order = new int[samples.Length];
            for (var i = 0; i < order.Length; i++) order[i] = i;

            for (var i = 1; i < order.Length; i++)
            for (var j = i; j > 0 && Area(samples[order[j]]) < Area(samples[order[j - 1]]); j--)
                (order[j], order[j - 1]) = (order[j - 1], order[j]);

            return samples[order[order.Length / 2]];
        }

        private static float Area(float2 size) => size.x * size.y;

        private static float Median(float[] samples)
        {
            var sorted = (float[])samples.Clone();
            System.Array.Sort(sorted);
            return sorted[sorted.Length / 2];
        }

        #endregion

        #region Sweep

        // The head slot is built like every other: the bake runs before the level starts, so no live frame.

        // ONE sub-sample per call so the slice budget bounds it; the slot's FIRST clears the grid and later
        // ones rasterize into it (an atomic MIN: a swept volume). All in the slot's OWN camera, since a grid
        // is addressed in exactly one. WARM_BOT.md section 3, "Sweep".

        private void SweepSlot(ref LevelState state)
        {
            var samples = SweepSamples();
            var frame = math.min(
                WarmMath.SubSampleFrame(_sweepSlot, _stride, _sweepSample, samples),
                FrameRules.LastFrameOf(_context.FrameDuration));
            var time = FrameUtils.ToTime(frame, _context.Framerate);
            var first = _sweepSample == 0;

            _clock.Restart();

            // Speed 1 and "not playing": a bake is not playback, and nothing in a built frame's
            // geometry depends on how fast it will later be played.
            var data = new FrameData(time, frame, false, 1f, default);
            _builder.BuildGeometry(ref _scratch, ref state, data, first);

            // Same discipline LevelPlayer.Simulate uses, and the same deliberate silence
            // ReflexLookahead keeps: a bake frame dropping objects degrades the plan, not the picture,
            // and one warning per slot on a heavy level would bury the log the player actually reads.
            if (_scratch.FrameIds.HasOverflow && TryGrowScratch())
                _builder.BuildGeometry(ref _scratch, ref state, data, first);

            _sweepMs += _clock.Elapsed.TotalMilliseconds;

            if (first)
            {
                var player = _scratch.FramePlayerData.Value;
                _slots[_sweepSlot] = new WarmSlot(_scratch.FrameInstances.CameraTransform,
                    player.Size, player.Speed, player.Visible, player.Controls);
                ClearSlot(_sweepSlot);
            }

            RasterizeSlot(_sweepSlot, _slots[_sweepSlot].Camera, ref state);

            _sweepSample++;
            Progress = 0.02f + 0.53f * (_sweepSlot * samples + _sweepSample) /
                (float)(_slotCount * samples);

            if (_sweepSample < samples) return;

            _sweepSample = 0;
            _sweepSlot++;

            if (_sweepSlot < _slotCount) return;

            _phase = WarmPhase.Plan;
            _planSlot = _slotCount - 1;
        }

        /// <summary> Sub-samples one slot actually gets. Never more than the slot has frames - two
        /// samples of a one-frame slot are the same frame twice. </summary>
        private int SweepSamples()
            => math.clamp(_settings.SweepSubSamples, 1, math.max(_stride, 1));

        /// <summary> Puts a slot's grid back to "nothing anywhere near", ready to be minimised into. </summary>
        private void ClearSlot(int slot)
        {
            var cells = _settings.CellCount;
            var slotBase = slot * cells;
            var clear = ReflexMath.EncodeClearance(_settings.InfluenceRadius, _settings.InfluenceRadius);

            for (var i = slotBase; i < slotBase + cells; i++) _grids[i] = clear;
        }

        private void RasterizeSlot(int slot, in RectTransform2D camera, ref LevelState state)
        {
            var cells = _settings.CellCount;
            var slotBase = slot * cells;

            if (!ReflexMath.IsUsableCamera(camera)) return;

            _clock.Restart();

            // THE REFLEX BOT'S RASTERIZER, USED VERBATIM. Two bots planning against two subtly
            // different clearance fields is exactly how one of them ends up wrong in a way nobody can
            // reproduce in the other, and this job is already the measured, Burst-gated one.
            new RasterizeClearanceGridJob
                {
                    ShapeSpace = _scratch.FrameIds.ShapeSpace,
                    ShapeIndex2Index = _scratch.FrameIds.ShapeIndex2Index,
                    ColliderIds = _scratch.FrameShapeInstances.ColliderIds,
                    GlobalActiveMasks = _scratch.FrameInstances.GlobalActiveMasks,
                    GlobalTransforms = _scratch.FrameInstances.GlobalTransforms,
                    CompositeShapes = state.CompositeShapes.CompositeShapes,
                    CameraTransform = camera,
                    Resolution = _settings.Resolution,
                    SlotBase = slotBase,
                    InfluenceRadius = _settings.InfluenceRadius,
                    UseTriangleDistance = _settings.UseTriangleDistance,
                    Cells = _grids,
                    Work = _work,
                    SkipSettledCells = true,
                }.Schedule(_scratch.FrameIds.ShapeSpace.ScheduleCount, constants.jobInnerBatchCount)
                .Complete();

            _sweepMs += _clock.Elapsed.TotalMilliseconds;
        }

        private bool TryGrowScratch()
        {
            var required = new FrameCapacities(
                _scratch.FrameIds.RequiredInstanceCount,
                _scratch.FrameIds.RequiredShapeOpaqueCount,
                _scratch.FrameIds.RequiredShapeTransparentCount,
                _scratch.FrameIds.RequiredEffectInstanceCount,
                _scratch.FrameIds.RequiredTextInstanceCount,
                _scratch.FrameIds.RequiredAudioTrackCount);

            var target = _playerSettings.Resolve(
                FrameCapacities.Scale(required, _playerSettings.GrowthFactor));
            return _scratch.EnsureCapacity(target).Any;
        }

        #endregion

        #region Plan

        // BACKWARDS, one layer per slot: that is what removes the predecessor array, since the trace re-asks
        // "which reachable cell has the lowest cost-to-end" a slot at a time.

        private void PlanLayer()
        {
            _clock.Restart();

            var cells = _settings.CellCount;
            var slot = _slots[_planSlot];
            var last = _planSlot == _slotCount - 1;

            var radius = PlanRadius(_planSlot);

            // A slot the level has taken control away on cannot be steered through, so the plan may
            // not spend a step there - the avatar goes where the level puts it and the route has no
            // say. Reach of zero is exactly that statement, and it needs no separate branch.
            var reach = slot.ControlsEnabled
                ? WarmMath.WalkReach(_context.WalkSpeedAt(slot),
                    WarmMath.SlotSeconds(_stride, _context.Framerate))
                : 0f;

            var cellSize = WarmMath.CellSize(slot.Camera.FullSize, _settings.Resolution);
            var kernel = (int2)math.ceil(reach / math.max(cellSize, 1e-4f));

            // THE DRIFT IS ADDRESSED, NOT DRAWN - keyed on the level's own seed and this slot's own
            // level time, exactly as the reflex bot's wander is. So it is movement that replays: the
            // same level at the same seed drifts the same way, on any machine, in any job order.
            var wander = ReflexMath.WanderDirection(_context.Seed,
                FrameUtils.ToTime(WarmMath.SlotToFrame(_planSlot, _stride), _context.Framerate),
                _settings.WanderPeriod);

            new PropagateWarmLayerJob
            {
                Grids = _grids,
                Costs = _costs,
                SlotBase = _planSlot * cells,
                NextBase = last ? -1 : (_planSlot + 1) * cells,
                Resolution = _settings.Resolution,
                Camera = slot.Camera,
                NextCamera = last ? slot.Camera : _slots[_planSlot + 1].Camera,
                Reach = reach,
                KernelCells = math.clamp(kernel, 0, _settings.Resolution),
                AvatarRadius = radius,
                InfluenceRadius = _settings.InfluenceRadius,
                EdgeWeight = _settings.EdgeWeight,
                Comfort = math.max(_settings.ComfortRadii * math.max(_context.RadiusAt(slot), 0f),
                    0f),
                HitPenalty = _settings.HitPenalty,
                OpennessWeight = _settings.OpennessWeight,
                CameraBiasWeight = _settings.CameraBiasWeight,
                CameraSweetSpot = _settings.CameraSweetSpot,
                WanderDirection = wander,
                WanderWeight = _settings.WanderWeight,
            }.Schedule(cells, constants.jobInnerBatchCount).Complete();

            _planMs += _clock.Elapsed.TotalMilliseconds;

            _planSlot--;
            Progress = 0.55f + 0.05f * (_slotCount - 1 - _planSlot) / _slotCount;

            if (_planSlot >= 0) return;

            _phase = WarmPhase.Trace;
        }

        #endregion

        #region Trace

        // ONE PASS, NOT SLICED, because it is one kernel scan per slot against thousands of Builds -
        // on the largest level this project has it is single-digit milliseconds, and splitting it
        // would cost more in bookkeeping than it saves in latency.

        private void Trace()
        {
            _clock.Restart();

            // The first waypoint is the avatar's EXACT position: snapping it moved the first target by up to
            // half a cell. Every later one is a cell centre, because that is what the plan answers in.
            _waypoints[0] = new WarmWaypoint(0, _context.StartPosition);

            Walk(0, _slotCount - 1, _settings.PlanWithDash);
            Refine(0, _slotCount - 1);

            _planHits = WarmMath.PredictedHits(_costs[Cell(0, _context.StartPosition)],
                _settings.HitPenalty);

            _planMs += _clock.Elapsed.TotalMilliseconds;

            _phase = WarmPhase.Verify;
            _verifyFrame = FrameRules.MinFrame;
            _replay = AvatarMovement.At(_context.StartPosition);
            if (_slotCount > 0) _checkpoints[0] = _replay;
        }

        /// <summary> Where in the next slot the cheapest rest-of-level is, from here.
        /// <paramref name="forgiveHit"/> is the i-frame window: while it is open a lethal landing
        /// costs nothing, so candidates are judged by where they LEAVE the route rather than by what
        /// they cross. </summary>
        private float2 BestStep(float2 from, float reach, in WarmSlot here, in WarmSlot next,
            int nextSlot, bool allowDash = false, float dashReach = 0f, bool forgiveHit = false)
        {
            var cellSize = WarmMath.CellSize(here.Camera.FullSize, _settings.Resolution);
            var span = allowDash ? math.max(reach, dashReach) : reach;
            var kernel = math.clamp((int2)math.ceil(span / math.max(cellSize, 1e-4f)), 0,
                _settings.Resolution);

            var spanSq = span * span;
            var best = float.MaxValue;
            var bestPoint = from;

            for (var dy = -kernel.y; dy <= kernel.y; dy++)
            for (var dx = -kernel.x; dx <= kernel.x; dx++)
            {
                var offset = new float2(dx, dy) * cellSize;
                if (math.lengthsq(offset) > spanSq) continue;

                var cell = WarmMath.WorldToCell(from + offset, _settings.Resolution, next.Camera);
                var point = WarmMath.CellToWorld(cell, _settings.Resolution, next.Camera);

                // CostAt, not the raw field, so a taboo reaches the step actually taken. Plus what the move
                // costs, which decides only a tie (most of an open stretch): see WarmMath.StepPenalty.
                var cost = CostAt(nextSlot, point, forgiveHit)
                           + WarmMath.StepPenalty(math.length(point - from), span,
                               _settings.StepBias);
                if (cost >= best) continue;

                best = cost;
                bestPoint = point;
            }

            return bestPoint;
        }

        // Smoothing is a look and may cost nothing else: a candidate is accepted only if the cost field says
        // the rest of the level is no worse from it AND both legs stay walkable in a slot (WARM_BOT.md s3).

        // Two proposals per waypoint per pass: the Laplacian pull takes the staircase off, the clearance
        // push moves the point at SUB-CELL resolution (WarmMath.SampleCoord). Neither may overrule the plan.

        /// <summary> Turns the traced staircase into a line an avatar can walk, and moves it off the
        /// obstacles the grid was too coarse to place exactly. The endpoints never move: they are
        /// where the stretch hands over. </summary>
        private void Refine(int from, int to)
        {
            if (_settings.SmoothPasses <= 0 || to - from < 2) return;

            var slotSeconds = WarmMath.SlotSeconds(_stride, _context.Framerate);

            for (var pass = 0; pass < _settings.SmoothPasses; pass++)
            for (var slot = from + 1; slot < to; slot++)
            {
                var previous = _waypoints[slot - 1].Position;
                var next = _waypoints[slot + 1].Position;

                TryMove(slot, previous, next, slotSeconds, ClearanceStep(slot), true);

                TryMove(slot, previous, next, slotSeconds,
                    math.lerp(_waypoints[slot].Position, (previous + next) * 0.5f,
                        _settings.SmoothWeight), false);
            }
        }

        /// <summary> One step up the interpolated clearance field, by central differences over half a
        /// cell. Returns the point unchanged where the field is flat. </summary>
        private float2 ClearanceStep(int slot)
        {
            var here = _waypoints[slot].Position;
            var cell = WarmMath.CellSize(_slots[slot].Camera.FullSize, _settings.Resolution);
            var half = cell * 0.5f;

            var gradient = new float2(
                ClearanceAt(slot, here + new float2(half.x, 0f))
                - ClearanceAt(slot, here - new float2(half.x, 0f)),
                ClearanceAt(slot, here + new float2(0f, half.y))
                - ClearanceAt(slot, here - new float2(0f, half.y)));

            var length = math.length(gradient);
            if (length <= math.EPSILON) return here;

            return here + gradient / length * math.length(cell) * _settings.RelaxStep;
        }

        /// <summary> Applies a proposed waypoint if it is reachable and no worse. </summary>
        private void TryMove(int slot, float2 previous, float2 next, float slotSeconds,
            float2 candidate, bool byClearance)
        {
            var here = _waypoints[slot];

            if (math.all(candidate == here.Position)) return;
            if (!Reaches(slot - 1, previous, candidate, slotSeconds)) return;
            if (!Reaches(slot, candidate, next, slotSeconds)) return;
            if (CostAt(slot, candidate) > CostAt(slot, here.Position)) return;

            // The push has to be judged by the thing the grid cannot see, or it would be rejected by
            // the very quantization it exists to defeat: inside one cell the cost is identical.
            if (byClearance
                && ClearanceAt(slot, candidate) <= ClearanceAt(slot, here.Position)) return;

            _waypoints[slot] = new WarmWaypoint(here.Frame, candidate, here.Dash);
        }

        // ONE definition of "how far a dashing slot gets": the trace picks with it and smoothing re-checks
        // against it. The dash's travel is AvatarMovement.GetDashReach, clamped to what fits in one slot.

        /// <summary> How far one slot gets by spending the dash in it. </summary>
        private float DashSpan(in WarmSlot here, float slotSeconds)
            => WarmMath.DashReach(_context.WalkSpeedAt(here),
                AvatarRules.DashSpeed * _context.SpeedsAt(here).Scale, AvatarRules.DashTime,
                slotSeconds);

        /// <summary> Whether the slot that LEAVES <paramref name="from"/> can cover the distance to
        /// <paramref name="to"/> - walking, or dashing if that slot already spends the dash. </summary>
        private bool Reaches(int slot, float2 from, float2 to, float slotSeconds)
        {
            var here = _slots[slot];
            var reach = here.ControlsEnabled
                ? WarmMath.WalkReach(_context.WalkSpeedAt(here), slotSeconds)
                : 0f;

            var distanceSq = math.distancesq(from, to);

            // A dashing slot has a FLOOR too, the smoothing pass's business: a smoothed point that shortened
            // a leg below it would leave a dash flag on a leg the game refuses. Reject, keep the leg.
            if (here.ControlsEnabled && _waypoints[slot].Dash)
            {
                var fraction = AvatarMovement.ResolveDashFraction(math.sqrt(distanceSq),
                    AvatarMovement.GetDashReach(_context.SpeedsAt(here).Scale));
                if (fraction <= 0f) return false;

                reach = math.max(reach, DashSpan(here, slotSeconds));
            }

            return distanceSq <= reach * reach;
        }

        private int Cell(int slot, float2 world)
            => slot * _settings.CellCount + ReflexMath.CellIndex(
                WarmMath.WorldToCell(world, _settings.Resolution, _slots[slot].Camera),
                _settings.Resolution);

        // ONE definition of "how fat is the avatar to the plan": the real radius plus the sampling margin.
        // The cost field was built with it, so every question about that field uses it.

        /// <summary> The radius the cost field was relaxed against, in a slot. </summary>
        private float PlanRadius(int slot)
        {
            var radius = math.max(_context.RadiusAt(_slots[slot]), 0f);
            return radius + ReflexMath.SamplingMargin(_slots[slot].Camera.FullSize,
                _settings.Resolution, _settings.SamplingMarginRadii * radius);
        }


        // What the finished route stands in and crosses, measured off the grids still in memory. A leg is
        // charged the way the DP does not charge it (a diagonal's shared corner cells). A dash leg is skipped
        // only while its OWN i-frames cover the whole slot (DashCoversSlot). WARM_BOT.md s3, hit counts.
        private void MeasureRoute()
        {
            _routeStandHits = 0;
            _routeCrossHits = 0;

            if (_waypoints == null || _slotCount <= 0) return;

            var slotSeconds = WarmMath.SlotSeconds(_stride, _context.Framerate);

            for (var slot = 0; slot < _slotCount; slot++)
            {
                var here = _waypoints[slot].Position;
                if (IsLethalCell(slot, here)) _routeStandHits++;

                if (slot + 1 >= _slotCount) continue;

                var next = _waypoints[slot + 1].Position;

                // A dashed leg is free only while its OWN i-frames last; a diagnostic must fail towards
                // over-charging, or it argues against a crossing cost on strength it never had.
                if (_waypoints[slot].Dash && DashCoversSlot(slot, here, next, slotSeconds)) continue;

                if (IsLethalCell(slot, here) || IsLethalCell(slot, next)) continue;

                var from = WarmMath.WorldToCell(here, _settings.Resolution, _slots[slot].Camera);
                var to = WarmMath.WorldToCell(next, _settings.Resolution, _slots[slot].Camera);
                var step = to - from;
                if (step.x == 0 || step.y == 0) continue;

                // The two cells a diagonal step shares a corner with, read in the DEPARTURE slot's
                // own camera and grid: the crossing happens inside that slot's window.
                if (IsLethalCellIndex(slot, new int2(to.x, from.y))
                    || IsLethalCellIndex(slot, new int2(from.x, to.y)))
                    _routeCrossHits++;
            }
        }

        /// <summary> Whether the dash spent LEAVING a waypoint keeps the avatar untouchable for the
        /// whole of the slot it is spent in. Asked through the same two methods the trace and the
        /// verifier ask, so the three cannot disagree about how long one dash protects. </summary>
        private bool DashCoversSlot(int slot, float2 from, float2 to, float slotSeconds)
        {
            var fraction = AvatarMovement.ResolveDashFraction(math.distance(from, to),
                AvatarMovement.GetDashReach(_context.SpeedsAt(_slots[slot]).Scale));

            return WarmMath.InvulnerableSlots(
                AvatarRules.DashInvulnerabilityTime * fraction, slotSeconds) >= 1;
        }

        /// <summary> Whether a cell INDEX is one the plan calls lethal, for the corner cells a leg
        /// passes through - <see cref="IsLethalCell"/> takes a world point instead. </summary>
        private bool IsLethalCellIndex(int slot, int2 cell)
        {
            var clamped = ReflexMath.ClampCell(cell, _settings.Resolution);
            var clearance = ReflexMath.DecodeClearance(
                _grids[slot * _settings.CellCount
                       + ReflexMath.CellIndex(clamped, _settings.Resolution)],
                _settings.InfluenceRadius);

            return clearance - PlanRadius(slot) <= 0f;
        }

        /// <summary> Whether the CELL a point falls in is one the plan calls lethal. Asked of the
        /// cell rather than of the point, because that is what the cost it forgives was built from. </summary>
        private bool IsLethalCell(int slot, float2 world)
        {
            var cell = WarmMath.WorldToCell(world, _settings.Resolution, _slots[slot].Camera);
            var clearance = ReflexMath.DecodeClearance(
                _grids[slot * _settings.CellCount + ReflexMath.CellIndex(cell, _settings.Resolution)],
                _settings.InfluenceRadius);

            return clearance - PlanRadius(slot) <= 0f;
        }

        /// <summary> How much room the field says there is at a world POINT, interpolated between the
        /// four cell centres around it rather than snapped to one. This is the reading the coarse
        /// grid throws away, and the only consumer is the refinement pass. </summary>
        private float ClearanceAt(int slot, float2 world)
        {
            var uv = ReflexMath.WorldToUv(world, _slots[slot].Camera);
            WarmMath.SampleCoord(uv, _settings.Resolution, out var cell, out var t);

            var slotBase = slot * _settings.CellCount;

            return WarmMath.Bilinear(
                CellClearance(slotBase, cell),
                CellClearance(slotBase, cell + new int2(1, 0)),
                CellClearance(slotBase, cell + new int2(0, 1)),
                CellClearance(slotBase, cell + new int2(1, 1)), t);
        }

        private float CellClearance(int slotBase, int2 cell)
            => ReflexMath.DecodeClearance(
                _grids[slotBase + ReflexMath.CellIndex(
                    ReflexMath.ClampCell(cell, _settings.Resolution), _settings.Resolution)],
                _settings.InfluenceRadius);

        #endregion

        #region Verify

        // The only reason this bot may claim anything about damage: it replays the route through
        // AvatarMovement against the narrowphase the damage path asks, counting hits as the game counts
        // them. Steps at the LEVEL's framerate: "zero damage" holds within measurement error.

        private void VerifyFrame(ref LevelState state)
        {
            if (_verifyFrame >= _context.FrameDuration)
            {
                // A window still open at the end of the level has to be settled, or the hits its best
                // flight took are never charged and the report claims a route cleaner than the one it
                // is about to hand over.
                if (_windowOpen) CloseFlight();
                if (_verifyFrame >= _context.FrameDuration) _phase = WarmPhase.Done;
                return;
            }

            var slot = math.clamp(WarmMath.FrameToSlot(_verifyFrame, _stride), 0, _slotCount - 1);
            var here = _slots[slot];

            _clock.Restart();

            var time = FrameUtils.ToTime(_verifyFrame, _context.Framerate);
            var data = new FrameData(time, _verifyFrame, false, 1f, default);
            _builder.BuildGeometry(ref _scratch, ref state, data);

            _verifyMs += _clock.Elapsed.TotalMilliseconds;

            // The position is tested BEFORE it is stepped: the game collides the circle stored last tick
            // against geometry one frame NEWER; damage lands before the step too. The radius gate is still
            // one frame off. WARM_BOT.md section 3, "Verify".

            // The three gates the game applies, in its order: hidden (no radius), dashing (radius zeroed),
            // inside the damage timeout (collision IGNORED, not merely survived).
            var radius = _context.RadiusAt(here);
            if (radius > 0f && !_replay.InInvulnerability(time, AvatarRules.DashInvulnerabilityTime)
                            && !_replay.DamageBlocked(time))
            {
                var hit = OverlapDetectionProvider.CollideShapes(_replay.Position, radius,
                    ref state, ref _scratch);

                if (hit.IsCollided)
                {
                    // Aimed exactly as AvatarController.Damage aims it, once: a shove that chased its source
                    // would become a pursuit, and the source may be gone a frame later.
                    _replay = _replay.Damage(time, _replay.Position - hit.CollisionPoint);

                    if (!_windowOpen)
                    {
                        // The first hit outside any window OPENS one and rewinds - it does not count
                        // yet. What it costs is decided by flying the whole window, several ways.
                        if (OpenWindow(slot)) return;

                        _verifiedHits++;
                    }
                    else
                    {
                        // Inside a window every hit is charged to the flight, not to the bake. The
                        // flight is flown to the END regardless: a hypothesis that is hit twice is
                        // worse than one hit once, and abandoning at the first hit cannot see that.
                        _windowHits++;
                        MarkTaboo(slot, here);
                    }
                }
            }

            // AFTER the collision, so the position tested above was the one carried in from the
            // previous frame and this one becomes what the NEXT frame's geometry is tested against.
            StepReplay(slot, here);

            _verifyFrame += _settings.VerifyStride;

            // A rolled-back percentage is the honest reading: clamping it forward made a window being
            // re-flown look like a bake that had stopped dead.
            Progress = 0.6f + 0.4f * math.saturate(
                (_verifyFrame - FrameRules.MinFrame) / (float)_context.FrameDuration);

            if (_windowOpen && _verifyFrame > WarmMath.SlotToFrame(_windowEnd, _stride)) CloseFlight();
        }

        /// <summary> One replayed frame of the avatar, driven by the route exactly as the follower
        /// will drive it at runtime. </summary>
        private void StepReplay(int slot, in WarmSlot here)
        {
            var time = FrameUtils.ToTime(_verifyFrame, _context.Framerate);
            var target = _waypoints.Length == 0
                ? _replay.Position
                : RouteTarget(_verifyFrame);

            // The run opens with an arrival the avatar cannot steer or dash through (AvatarRules.SpawnTime),
            // and the replay sits through it. Only the START is modelled. Hit counting is NOT gated: the
            // ramp is real seconds against the level clock, and over-counting is the safe direction.
            var steerable = here.ControlsEnabled && time >= AvatarRules.SpawnTime;

            // The dash is launched here or the verification is of a different route; the cooldown is asked
            // exactly as the avatar asks it, so a dash the game would swallow is swallowed here too.
            if (steerable && IsDashingAt(_verifyFrame)
                          && !_replay.InDash(time)
                          && _replay.CanDash(time))
            {
                // The same question the game asks, through the same method: below MinDashFraction there is no
                // dash, and a shorter one has shorter i-frames and a shorter cooldown.
                var fraction = AvatarMovement.ResolveDashFraction(
                    math.length(target - _replay.Position),
                    AvatarMovement.GetDashReach(_context.SpeedsAt(here).Scale));

                if (fraction > 0f) _replay = _replay.StartDash(time, fraction);
            }

            // The knockback outranks the dash, exactly as AvatarMovement orders its own branches: a
            // dash that still steered during a shove would let a player cancel their own knockback.
            var dt = _context.FrameSeconds * math.max(_settings.VerifyStride, 1);
            _replay = _replay.Step(steerable, target, float2.zero,
                _context.SpeedsAt(here), time, dt, out _);

            // ExposedSinceDash is the second half of the cooldown, counted per VERIFIED frame (a coarse
            // VerifyStride under-claims). The game CLAMPS the avatar into this frame's camera every frame
            // and AvatarMovement does not, so the replay adds it back (real radius). WARM_BOT.md section 3.
            _replay = _replay.Advance(CollisionUtils.ClampCircleInRect(
                _replay.Position, _context.RadiusAt(here),
                _scratch.FrameInstances.CameraTransform));

            _replay = _replay.Observe(time, AvatarRules.DashInvulnerabilityTime);

            // A slot boundary is where a repair may rewind to, so the replay's own state is recorded
            // there and nowhere else - a checkpoint per frame would be the same array the backward
            // plan already refused to hold.
            if (slot >= 0 && slot < _checkpoints.Length
                          && _verifyFrame >= WarmMath.SlotToFrame(slot, _stride)
                          && _verifyFrame < WarmMath.SlotToFrame(slot, _stride) + _settings.VerifyStride)
                _checkpoints[slot] = _replay;
        }

        /// <summary> Whether the route spends the dash across this frame. The same question
        /// WarmRoute.IsDashing answers at runtime, asked here against the array the route is still
        /// being built in. </summary>
        private bool IsDashingAt(int frame)
        {
            if (_waypoints.Length == 0) return false;

            var index = math.clamp((frame - _waypoints[0].Frame) / _stride, 0, _waypoints.Length - 1);
            return _waypoints[index].Dash;
        }

        private float2 RouteTarget(int frame)
        {
            var index = math.clamp((frame - _waypoints[0].Frame) / _stride, 0, _waypoints.Length - 1);
            if (index + 1 >= _waypoints.Length) return _waypoints[index].Position;

            var from = _waypoints[index];
            var to = _waypoints[index + 1];
            return WarmMath.RouteTarget(from.Position, to.Position, from.Frame, to.Frame,
                frame, from.Dash);
        }

        #endregion

        #region Repair

        // A hit opens a window, flown several ways to its END and scored by hits; the best flight is kept
        // when attempts or clock run out. Each hypothesis reaches further back. Giving up is an OUTCOME, not
        // a failure: the best route plays and the report says what to expect. WARM_BOT.md s3, "Repair".

        /// <summary> Starts working on the stretch around a hit. False when repair is switched off or
        /// its global ceiling is reached, in which case the hit is simply counted. </summary>
        private bool OpenWindow(int hitSlot)
        {
            if (_settings.MaxRepairPasses <= 0) return false;
            if (_windowsClosed >= MaxRepairWindows) return false;

            _windowOpen = true;
            _windowHitSlot = hitSlot;
            _windowEnd = math.min(hitSlot + _settings.RepairSlotsAfter, _slotCount - 1);

            // As deep as the last hypothesis will reach and no deeper - it is the range the base
            // route is snapshotted over, so every hypothesis starts from the same untouched plan
            // instead of compounding the last one's changes.
            _windowFloor = WarmMath.RepairFloor(hitSlot, _settings.RepairSlotsBefore,
                _settings.RepairSlotsBeforeMax, _settings.MaxRepairPasses);

            SaveWindow(_windowBase, _windowBaseChecks);

            _windowAttempt = 0;
            _windowHits = 0;
            _windowBestHits = int.MaxValue;
            _windowBestAttempt = 0;
            _windowWorkMs = 0d;
            ClearTaboo();

            // Attempt 0 flies the ORIGINAL plan, so what the hypotheses must beat is measured. From the first
            // anchor, not the floor: the stretch before it is hit-free and re-planned by no hypothesis.
            _windowAnchor = WarmMath.RepairAnchor(hitSlot, 0, _settings.RepairSlotsBefore,
                _windowFloor);
            RewindTo(_windowAnchor);
            return true;
        }

        /// <summary> Scores the flight that just finished and either starts the next hypothesis or
        /// keeps the best one and moves past the window. </summary>
        private void CloseFlight()
        {
            if (_windowHits < _windowBestHits)
            {
                _windowBestHits = _windowHits;
                _windowBestAttempt = _windowAttempt;
                _windowBestExit = _replay;
                SaveWindow(_windowBest, _windowBestChecks);
            }

            var elapsed = _windowWorkMs;

            // Two triggers: this flight was hit (next hypothesis), or hypotheses or the window's clock ran
            // out. The clock matters as much as the count: expensive hypotheses held the percentage still.
            var exhausted = _windowAttempt >= _settings.MaxRepairPasses
                            || elapsed >= _settings.RepairWindowMs;

            if (_windowBestHits == 0 || exhausted)
            {
                RestoreWindow(_windowBest, _windowBestChecks);

                _verifiedHits += _windowBestHits;
                _repairPasses += _windowAttempt;
                _windowsClosed++;
                _windowOpen = false;
                ClearTaboo();

                // Resume from the far side on the replay state that BEST flight ended with, so what
                // follows continues the route that was actually kept rather than the last one tried.
                _replay = _windowBestExit;
                _verifyFrame = WarmMath.SlotToFrame(_windowEnd, _stride) + _settings.VerifyStride;
                return;
            }

            _windowAttempt++;

            // Every hypothesis starts from the untouched plan, so attempt three is "further back with
            // a taboo" rather than "further back with whatever attempts one and two left behind".
            RestoreWindow(_windowBase, _windowBaseChecks);

            // FURTHER BACK EVERY TIME, to the floor - see WarmMath.RepairAnchor.
            _windowAnchor = WarmMath.RepairAnchor(_windowHitSlot, _windowAttempt,
                _settings.RepairSlotsBefore, _windowFloor);

            _clock.Restart();
            Walk(_windowAnchor, _windowEnd, _settings.RepairWithDash);
            Refine(_windowAnchor, _windowEnd);
            _repairMs += _clock.Elapsed.TotalMilliseconds;

            _windowHits = 0;
            RewindTo(_windowAnchor);
        }

        /// <summary> Puts the replay back to a slot boundary and points the playhead at it. </summary>
        private void RewindTo(int slot)
        {
            var at = math.clamp(slot, 0, _checkpoints.Length - 1);
            _replay = _checkpoints[at];
            _verifyFrame = WarmMath.SlotToFrame(at, _stride);
        }

        /// <summary> Copies the window's route and the replay states along it out of the bake. </summary>
        private void SaveWindow(WarmWaypoint[] into, AvatarMovement[] checks)
        {
            var length = math.min(_windowEnd - _windowFloor + 1, into.Length);
            for (var i = 0; i < length; i++)
            {
                into[i] = _waypoints[_windowFloor + i];
                checks[i] = _checkpoints[_windowFloor + i];
            }
        }

        /// <summary> Puts both back. </summary>
        private void RestoreWindow(WarmWaypoint[] from, AvatarMovement[] checks)
        {
            var length = math.min(_windowEnd - _windowFloor + 1, from.Length);
            for (var i = 0; i < length; i++)
            {
                _waypoints[_windowFloor + i] = from[i];
                _checkpoints[_windowFloor + i] = checks[i];
            }
        }

        // A taboo is how a hypothesis differs from its predecessor, and a PENALTY, not a ban: a corridor the
        // route must pass through is where a hit happens, and a ban makes the window unsolvable.

        private void MarkTaboo(int slot, in WarmSlot here)
        {
            // Wide enough to move the route off the line it was on, and it widens with each attempt
            // for the same reason the window reaches further back: a near miss and a head-on are the
            // same event to the grid, and only the wider berth separates them.
            var cell = WarmMath.CellSize(here.Camera.FullSize, _settings.Resolution);
            _tabooRadius = math.length(cell) * (1 + _windowAttempt);

            // Full is not an error and must not throw away the marks already held: the first few
            // hits of a window are the ones the next hypothesis has to avoid, and a window that
            // takes nine is one where the route is wrong rather than one where a point is.
            if (_tabooCount >= MaxTaboos) return;

            _tabooCentres[_tabooCount] = _replay.Position;
            _tabooSlots[_tabooCount] = slot;
            _tabooCount++;
        }

        private void ClearTaboo()
        {
            _tabooRadius = 0f;
            _tabooCount = 0;
        }

        /// <summary> The plan's cost of standing at a world point in a slot, with whatever taboo the
        /// current hypothesis carries. <paramref name="forgiveHit"/> drops the penalty for the
        /// landing cell alone - what an open i-frame window actually means. </summary>
        private float CostAt(int slot, float2 world, bool forgiveHit = false)
        {
            var cost = _costs[Cell(slot, world)];

            if (_tabooRadius > 0f)
            {
                var radiusSq = _tabooRadius * _tabooRadius;

                for (var i = 0; i < _tabooCount; i++)
                {
                    if (math.abs(slot - _tabooSlots[i]) > TabooSlots) continue;
                    if (math.distancesq(world, _tabooCentres[i]) >= radiusSq) continue;

                    cost += _settings.HitPenalty;
                    break;
                }
            }

            // One hit's worth, not the whole cost: the field is cost-to-END, and the i-frames cover only the
            // crossing made now, so later hits stay in the number (a dash cannot buy a worse route).
            if (forgiveHit && IsLethalCell(slot, world)) cost -= _settings.HitPenalty;

            return cost;
        }

        // ONE forward walk for the first trace and every repair hypothesis. The cost field is still WALK-ONLY
        // (a cooldown is a state dimension), so a dash is taken opportunistically where the cell it reaches
        // is strictly cheaper. The cooldown is rounded UP: never ask for a dash the game would swallow.

        // The dash is spent on the HARD places only, for its i-frames (a lethal stretch costs nothing to
        // cross), both halves scaled by the dash fraction actually planned. If the walk is about to be hit
        // and the dash is up, dash; it is taken only when the forgiven cost beats walking. WARM_BOT.md s3.

        /// <summary> Traces the route forward across one stretch, spending the dash to cross what
        /// would otherwise be a hit. </summary>
        private void Walk(int from, int to, bool allowDash)
        {
            // Every hypothesis re-walks a stretch that was already counted, so the dashes inside it
            // are un-counted first - otherwise the tally measures how hard the bake worked rather
            // than what the route it kept actually does.
            for (var slot = from; slot < to; slot++)
                if (_waypoints[slot].Dash)
                    _dashes--;

            var position = _waypoints[from].Position;
            var slotSeconds = WarmMath.SlotSeconds(_stride, _context.Framerate);

            // The cooldown is the FULL constant while the i-frames are per dash (under-claiming direction).
            // A short dash comes back sooner than this asks (costs reach), but a full window claimed for a
            // third of a dash would cross a lethal stretch on protection that lapses halfway.
            var cooldownSlots = WarmMath.CooldownSlots(AvatarRules.DashCooldown, slotSeconds);

            // A FLAG, not a sentinel slot: `slot - int.MinValue` overflows int32, so the cooldown guard was
            // false for every slot and the dash branch unreachable (WARM_BOT.md section 3, "Trace").
            var lastDashSlot = 0;
            var hasDashed = false;
            var invulnerableUntil = -1;

            for (var slot = from; slot < to; slot++)
            {
                var here = _slots[slot];
                var next = _slots[slot + 1];

                var walk = here.ControlsEnabled
                    ? WarmMath.WalkReach(_context.WalkSpeedAt(here), slotSeconds)
                    : 0f;

                var mayDash = allowDash && here.ControlsEnabled
                                        && (!hasDashed || slot - lastDashSlot >= cooldownSlots);

                // Still inside a window opened earlier: this slot is crossed for free whatever it
                // holds, so the route is free to pick its exit rather than its passage.
                var covered = slot + 1 <= invulnerableUntil;

                var walked = BestStep(position, walk, here, next, slot + 1, false, 0f, covered);
                var walkedCost = CostAt(slot + 1, walked, covered);

                // The two ways a walk gets hit: it steps INTO something, or it is already standing in
                // something and cannot walk clear of it this slot.
                var threatened = !covered
                                 && (IsLethalCell(slot + 1, walked) || IsLethalCell(slot, position));

                var dashed = walked;
                var spend = false;
                var fraction = 0f;

                if (mayDash && threatened)
                {
                    dashed = BestStep(position, walk, here, next, slot + 1, true,
                        DashSpan(here, slotSeconds), true);

                    // The same question the game asks, through the same method: a leg under MinDashFraction
                    // is refused by the game, so drop back to `walked` (chosen without the hit forgiven).
                    fraction = AvatarMovement.ResolveDashFraction(math.length(dashed - position),
                        AvatarMovement.GetDashReach(_context.SpeedsAt(here).Scale));

                    spend = fraction > 0f && CostAt(slot + 1, dashed, true) < walkedCost;
                }

                if (spend)
                {
                    lastDashSlot = slot;
                    hasDashed = true;

                    // The window is THIS dash's, not the constant's: a third of the reach buys a third of the
                    // i-frames, and the verifier will produce exactly that when it replays this slot.
                    invulnerableUntil = slot + WarmMath.InvulnerableSlots(
                        AvatarRules.DashInvulnerabilityTime * fraction, slotSeconds);

                    _dashes++;
                }

                _waypoints[slot] = _waypoints[slot].WithDash(spend);
                position = spend ? dashed : walked;
                _waypoints[slot + 1] = new WarmWaypoint(
                    WarmMath.SlotToFrame(slot + 1, _stride), position);
            }
        }

        #endregion

        private void Finish()
        {
            _phase = WarmPhase.Done;
            Progress = 1f;

            MeasureRoute();

            var report = new WarmBakeReport(_stride, _slotCount, _strideRaised, _planHits,
                _verifiedHits, _windowsClosed, _repairPasses, _dashes, _sweepMs, _planMs, _verifyMs,
                _repairMs, _routeStandHits, _routeCrossHits);

            // Null when the bake never got past calibration - an empty level, or one whose stride
            // resolved to nothing to plan. The driver reads that as "no route" and declines, which is
            // the same answer a cancelled bake gives.
            Result = _waypoints == null || _waypoints.Length == 0
                ? null
                : new WarmRoute(_waypoints, _stride, _context.Key, report);
        }

        private enum WarmPhase
        {
            Calibrate = 0,
            Sweep = 1,
            Plan = 2,
            Trace = 3,
            Verify = 4,
            Done = 5,
        }
    }
}