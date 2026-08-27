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
using BH.SDK.Rules;
using BH.Shared;
using BH.Shared.Transforms;
using BH.Shared.Utils;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace BH.GamePlayer.Bots.Warm
{
    // THE WARM BOT'S WHOLE COST, AND THE ONLY THING IN THIS PROJECT THAT LOOKS AT A LEVEL ALL AT ONCE.
    //
    // Five phases, run in order, each one sliced across frames so the loading screen keeps animating
    // and the player keeps a way out:
    //
    //   CALIBRATE - build a handful of frames spread across the level to see how big its camera and
    //            its avatar actually are, and resolve the stride from that. It comes FIRST because
    //            the stride decides how much memory the sweep takes, so nothing can be allocated
    //            until it has run. See WarmMath.StrideForCell for why guessing is not an option.
    //   SWEEP  - build every planning frame into one scratch state and rasterize its clearance grid.
    //            Thousands of Builds. This is where nearly all the time goes.
    //   PLAN   - relax a cost-to-end backwards over those grids, one layer per slot. No Builds at all,
    //            and cheap enough to be a rounding error against the sweep.
    //   TRACE  - walk that field forwards from where the avatar stands, turning it into waypoints.
    //   VERIFY - replay the route through the REAL movement model against the REAL narrowphase, one
    //            level frame at a time. A second Build pass, and the only reason the bot may claim
    //            anything about damage at all.
    //
    // WHY A STEP MACHINE RATHER THAN AN async METHOD: every phase reads `ref LevelState`, and a ref
    // cannot cross an await. So the loop lives in the caller - which is one line - and the phases
    // live here, where they belong. `Step` also times its own slice, so this assembly never learns
    // that a loading screen exists.
    //
    // MEMORY IS TAKEN FOR THE BAKE AND GIVEN BACK AT THE END OF IT, which is the opposite of the rule
    // ReflexLookahead states in its own header, and deliberately so. That rule is right for a ring of
    // thirty grids reused every tick; these are thousands of grids read exactly once, tens of
    // megabytes of them, and holding them for the session would cost more than the rest of the game.
    // What survives a bake is the WarmRoute, which is a few hundred kilobytes.
    //
    // NOTHING HERE TOUCHES THE LIVE FRAME STATE. It builds into a scratch of its own, exactly as the
    // reflex lookahead does, which is what lets a bake run between a level being built and its first
    // frame being drawn.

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
        private WarmReplayCheckpoint[] _checkpoints;

        // NOT READONLY ANY MORE, and that is the whole shape of the calibration phase: the stride is
        // resolved from the level's own geometry rather than authored, and everything sized by it -
        // the grids, the costs, the waypoints - is allocated only once it is known.
        private int _stride;
        private int _slotCount;
        private bool _strideRaised;

        private readonly System.Diagnostics.Stopwatch _clock = new();
        private readonly System.Diagnostics.Stopwatch _slice = new();

        // ITS OWN STOPWATCH, because _clock is restarted by every Build and every job in the phases
        // around it - reading a window's age off that would measure the last build instead.
        private readonly System.Diagnostics.Stopwatch _windowClock = new();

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
        private int _planSlot;
        private int _verifyFrame;

        private double _sweepMs;
        private double _planMs;
        private double _verifyMs;
        private double _repairMs;

        private int _planHits;
        private int _verifiedHits;
        private int _repairPasses;

        // The replay's own avatar, carried across slices. It is not an AvatarController - that type
        // lives three assemblies up and owns a clock, an emote and a squish spring none of which move
        // the avatar. What it shares with the real one is AvatarStepMath, which is the whole point.
        private WarmReplayCheckpoint _replay;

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

        // THE CHECKPOINTS TRAVEL WITH THE WAYPOINTS, and forgetting that is a silent corruption. A
        // checkpoint is the replay's state at a slot boundary FOR A PARTICULAR ROUTE; restoring the
        // best flight's waypoints while leaving the last flight's checkpoints behind leaves the two
        // disagreeing, and the next window to anchor inside this one rewinds onto a state that never
        // belonged to the route it is about to fly.
        private WarmReplayCheckpoint[] _windowBaseChecks;
        private WarmReplayCheckpoint[] _windowBestChecks;
        private WarmReplayCheckpoint _windowBestExit;
        private int _windowsClosed;

        // WHERE THE LAST FLIGHT WAS HIT, AND HOW WIDE A BERTH THE NEXT ONE MUST GIVE IT. A hypothesis
        // that only re-ran the same planner would return the same route; this is what makes the next
        // one a different question. Zero radius means no taboo is in force.
        private float2 _tabooCentre;
        private float _tabooRadius;
        private bool _hasTaboo;

        public WarmBake(LevelPlayerSettings playerSettings, in WarmRuntimeSettings settings,
            in WarmBakeContext context, FrameCapacities capacities)
        {
            _playerSettings = playerSettings;
            _settings = settings;
            _context = context;
            _builder = new LevelFrameStateBuilder(playerSettings);

            _scratch = new LevelFrameState(playerSettings.Resolve(capacities));
            _work = new NativeArray<long>(4, Allocator.Persistent);

            _replay = WarmReplayCheckpoint.At(context.StartPosition);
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

        // ONE SLICE OF ONE FRAME. The budget is wall clock rather than a work count because what is
        // being protected is the FRAME, and the three phases cost wildly different amounts per unit -
        // a Build is milliseconds, a plan layer is microseconds. Counting work would need three
        // different counts tuned against three different machines; a clock needs none.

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

        // WHAT A CELL IS WORTH IN WORLD UNITS IS A PROPERTY OF THE LEVEL, NOT OF THE SETTINGS, and
        // until it is known the stride cannot be. A camera 20 units across and one 107 units across
        // are both ordinary here, and they need strides five times apart before the plan can move at
        // all - so the honest order is measure, then decide, then allocate.
        //
        // FIVE FRAMES, SPREAD, AND A MEDIAN. One frame is not enough: a level that opens zoomed out
        // on a title card would be planned for the whole of its length against that one frame. The
        // median is what makes a zoom stunt a sample rather than the answer.
        //
        // IT COSTS FIVE BUILDS. Against the thousands the sweep pays that is nothing, and it usually
        // SAVES far more than it costs, since a stride raised from 2 to 10 is five times fewer slots
        // to build.

        private void CalibrateSample(ref LevelState state)
        {
            var frame = _context.FrameDuration <= 1
                ? 0
                : (int)((long)_calibrationSample * (_context.FrameDuration - 1) /
                        math.max(CalibrationSamples - 1, 1));

            _clock.Restart();
            var data = new FrameData(FrameUtils.ToTime(frame, _context.Framerate), frame, false, 1f,
                default);
            _builder.BuildGeometry(ref _scratch, ref state, data);
            _sweepMs += _clock.Elapsed.TotalMilliseconds;

            var camera = _scratch.FrameInstances.CameraTransform;
            var player = _scratch.FramePlayerData.Value;

            _calibrationCameras[_calibrationSample] = math.abs(camera.FullSize);
            _calibrationSpeeds[_calibrationSample] = _context.MoveSpeed *
                AvatarStepMath.GetSpeedScale(player.Size, player.Speed, _context.SizeSpeedInfluence);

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
            _checkpoints = new WarmReplayCheckpoint[_slotCount];

            // Sized by the WIDEST a window can be - the furthest a hypothesis may reach back plus the
            // furthest it may reach forward - so the two snapshots are taken once and never grow.
            var window = math.min(
                _settings.RepairSlotsBeforeMax + _settings.RepairSlotsAfter + 1, _slotCount);
            _windowBase = new WarmWaypoint[window];
            _windowBest = new WarmWaypoint[window];
            _windowBaseChecks = new WarmReplayCheckpoint[window];
            _windowBestChecks = new WarmReplayCheckpoint[window];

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

        // THE HEAD SLOT IS BUILT LIKE EVERY OTHER ONE, unlike the reflex bot's ring - which rasterizes
        // its head from the LIVE frame because that frame is exactly what the collision pass is
        // testing this tick. There is no live frame here: the bake runs before the level starts, so
        // every slot including the first is a future one.

        private void SweepSlot(ref LevelState state)
        {
            var frame = WarmMath.SlotToFrame(_sweepSlot, _stride);
            var time = FrameUtils.ToTime(frame, _context.Framerate);

            _clock.Restart();

            // Speed 1 and "not playing": a bake is not playback, and nothing in a built frame's
            // geometry depends on how fast it will later be played.
            var data = new FrameData(time, frame, false, 1f, default);
            _builder.BuildGeometry(ref _scratch, ref state, data);

            // Same discipline LevelPlayer.Simulate uses, and the same deliberate silence
            // ReflexLookahead keeps: a bake frame dropping objects degrades the plan, not the picture,
            // and one warning per slot on a heavy level would bury the log the player actually reads.
            if (_scratch.FrameIds.HasOverflow && TryGrowScratch())
                _builder.BuildGeometry(ref _scratch, ref state, data);

            _sweepMs += _clock.Elapsed.TotalMilliseconds;

            var camera = _scratch.FrameInstances.CameraTransform;
            var player = _scratch.FramePlayerData.Value;

            _slots[_sweepSlot] = new WarmSlot(camera, player.Size, player.Speed, player.Visible,
                player.Controls);

            RasterizeSlot(_sweepSlot, camera, ref state);

            _sweepSlot++;
            Progress = 0.02f + 0.53f * _sweepSlot / _slotCount;

            if (_sweepSlot < _slotCount) return;

            _phase = WarmPhase.Plan;
            _planSlot = _slotCount - 1;
        }

        private void RasterizeSlot(int slot, in RectTransform2D camera, ref LevelState state)
        {
            var cells = _settings.CellCount;
            var slotBase = slot * cells;

            var clear = ReflexMath.EncodeClearance(_settings.InfluenceRadius, _settings.InfluenceRadius);
            for (var i = slotBase; i < slotBase + cells; i++) _grids[i] = clear;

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

        // BACKWARDS, ONE LAYER PER SLOT, and the direction is what removes the predecessor array. A
        // forward relaxation would have to remember which cell each cell came from - another whole
        // slots x cells buffer, doubling what the bake holds - while a backward one lets the trace
        // re-ask "which reachable cell has the lowest cost-to-end" a slot at a time, for the price of
        // one kernel scan per waypoint rather than per cell.

        private void PlanLayer()
        {
            _clock.Restart();

            var cells = _settings.CellCount;
            var slot = _slots[_planSlot];
            var last = _planSlot == _slotCount - 1;

            var radius = _context.RadiusAt(slot)
                         + ReflexMath.SamplingMargin(slot.Camera.FullSize, _settings.Resolution,
                             _settings.SamplingMarginRadii * math.max(_context.RadiusAt(slot), 0f));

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

            var position = _context.StartPosition;

            for (var slot = 0; slot < _slotCount; slot++)
            {
                var here = _slots[slot];
                var cell = WarmMath.WorldToCell(position, _settings.Resolution, here.Camera);

                // The first waypoint is where the avatar ALREADY IS, snapped to the grid it will be
                // planned on. Planning a first move away from the start would have the follower
                // sprinting sideways on frame one for no reason the player can see.
                position = WarmMath.CellToWorld(cell, _settings.Resolution, here.Camera);
                _waypoints[slot] = new WarmWaypoint(WarmMath.SlotToFrame(slot, _stride), position);

                if (slot + 1 >= _slotCount) break;

                var next = _slots[slot + 1];
                var reach = here.ControlsEnabled
                    ? WarmMath.WalkReach(_context.WalkSpeedAt(here),
                        WarmMath.SlotSeconds(_stride, _context.Framerate))
                    : 0f;

                position = BestStep(position, reach, here, next, slot + 1);
            }

            _planHits = WarmMath.PredictedHits(_costs[Cell(0, _context.StartPosition)],
                _settings.HitPenalty);

            _planMs += _clock.Elapsed.TotalMilliseconds;

            _phase = WarmPhase.Verify;
            _verifyFrame = 0;
            _replay = WarmReplayCheckpoint.At(_context.StartPosition);
            if (_slotCount > 0) _checkpoints[0] = _replay;
        }

        /// <summary> Where in the next slot the cheapest rest-of-level is, from here. </summary>
        private float2 BestStep(float2 from, float reach, in WarmSlot here, in WarmSlot next,
            int nextSlot, bool allowDash = false, float dashReach = 0f)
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

                // CostAt rather than the raw field, so a hypothesis carrying a taboo actually steers
                // around it - the taboo has to reach the step that is taken, not only the cost the
                // step is compared by.
                var cost = CostAt(nextSlot, point);
                if (cost >= best) continue;

                best = cost;
                bestPoint = point;
            }

            return bestPoint;
        }

        private int Cell(int slot, float2 world)
            => slot * _settings.CellCount + ReflexMath.CellIndex(
                WarmMath.WorldToCell(world, _settings.Resolution, _slots[slot].Camera),
                _settings.Resolution);

        #endregion

        #region Verify

        // THE ONLY REASON THIS BOT MAY CLAIM ANYTHING ABOUT DAMAGE. Everything before it reasons about
        // a grid whose cells are several times wider than the avatar; this replays the route through
        // AvatarStepMath - the same function the player's own avatar is moved by - and asks the same
        // narrowphase the damage path asks. A hit here is ground truth.
        //
        // TWO THINGS IT KNOWINGLY DOES NOT REPRODUCE, both stated rather than hidden:
        //
        //   IT STEPS AT THE LEVEL'S FRAMERATE, not at the display's. A player at 165 fps takes smaller
        //   steps towards the same targets, and the chase converges rather than diverging, so the
        //   positions agree to well under the avatar's own radius - but they are not identical, and
        //   this is the reason "zero damage" is qualified as "to within measurement error".
        //
        //   IT DOES NOT KNOCK THE AVATAR BACK on a hit it finds. A knockback would invalidate every
        //   frame after it, so the replay would be measuring a route nobody is going to fly; the
        //   repair pass is what answers a hit, and it answers it by changing the route rather than by
        //   simulating the consequences of keeping it.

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

            StepReplay(slot, here);

            var radius = _context.RadiusAt(here);
            if (radius > 0f && !_replay.Invulnerable(time, _context.DashInvulnerabilityTime))
            {
                var hit = OverlapDetectionProvider.CollideShapes(_replay.Position, radius,
                    ref state, ref _scratch);

                if (hit.IsCollided)
                {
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
                        if (!_hasTaboo) MarkTaboo(here);
                    }
                }
            }

            _verifyFrame += _settings.VerifyStride;

            // A ROLLED-BACK PERCENTAGE IS THE HONEST READING, and the monotonic one this replaced was
            // the worse of the two mistakes. Clamping it forward made a window being re-flown look
            // like a bake that had stopped dead - the number sat still for as long as the hypotheses
            // took, which on a dense level is tens of seconds. Letting it walk backwards says what is
            // actually happening: this stretch is being tried again, further back each time.
            Progress = 0.6f + 0.4f * math.saturate(_verifyFrame / (float)_context.FrameDuration);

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

            // THE DASH IS LAUNCHED HERE OR THE VERIFICATION IS OF A DIFFERENT ROUTE. The repair pass
            // plans around crossing something with i-frames; a replay that walked those slots instead
            // would report the hit the dash exists to avoid, and the repair would go round again
            // chasing a route it already had. The cooldown is asked exactly as the avatar asks it, so
            // a dash the game would swallow is swallowed here too.
            if (here.ControlsEnabled && IsDashingAt(_verifyFrame)
                                     && !_replay.InDash(time, _context.DashTime)
                                     && _replay.CanDash(time, _context.DashCooldown))
                _replay = _replay.StartDash(time, target - _replay.Position);

            var inDash = _replay.InDash(time, _context.DashTime);
            var state = new AvatarStepState(_replay.Position, 0f, inDash, false,
                _replay.DashHadMove, _replay.DashDirection, float2.zero);

            var dt = _context.FrameSeconds * math.max(_settings.VerifyStride, 1);
            var step = AvatarStepMath.Step(state, here.ControlsEnabled, target, float2.zero,
                _context.SpeedsAt(here), dt);

            _replay = _replay.Advance(step.Position);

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
            var span = math.max(to.Frame - from.Frame, 1);
            var t = math.saturate((frame - from.Frame) / (float)span);
            return math.lerp(from.Position, to.Position, t);
        }

        #endregion

        #region Repair

        // A HIT OPENS A WINDOW, AND THE WINDOW IS FLOWN SEVERAL WAYS BEFORE THE BEST ONE IS KEPT.
        //
        // The version this replaced re-planned on the first hit and rewound - which sounds the same
        // and is not, for two reasons that both showed up as the loading screen sitting at one
        // percentage for half a minute:
        //
        //   IT RE-RAN THE SAME COMPUTATION. Replan is deterministic, so a second attempt over the
        //   same window produced the same route, and a third produced it again. Three attempts, one
        //   answer, three times the cost. A retry is only worth anything if it asks a DIFFERENT
        //   question, which is what the hypotheses below are.
        //
        //   IT COULD NOT COMPARE. Abandoning a flight at its first hit tells you that it was hit, not
        //   how badly - so a hypothesis that would have been hit once was indistinguishable from one
        //   that would have been hit five times, and there was nothing to pick between them when the
        //   attempts ran out.
        //
        // So: every flight runs to the window's END and is scored by the hits it takes; the best
        // scoring flight is restored when the attempts or the clock run out. Two triggers, exactly as
        // asked for - a flight that was hit moves to the next hypothesis, and running out of
        // hypotheses or of time keeps the optimum of everything found and walks on.
        //
        // EACH HYPOTHESIS REACHES FURTHER BACK, up to RepairSlotsBeforeMax. A hit is usually the
        // consequence of a decision taken well before it - the route committed to the wrong side of
        // something a second earlier - so widening the window is what lets the planner unmake that
        // decision instead of rearranging the last few slots in front of an unavoidable wall.
        //
        // THE DASH IS SPENT HERE AND NOWHERE ELSE. A dash has a cooldown; a cooldown is a state
        // dimension; multiplying every layer of a whole-level DP by it is exactly the memory this
        // design cannot afford. A window a few hundred slots wide can pay for it.
        //
        // GIVING UP IS AN OUTCOME, NOT A FAILURE. The bot still plays the best route found; the report
        // says how many times it expects to be touched, and the player is told. That is decision 1 of
        // the plan: zero damage is the objective, not the launch condition.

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
            _windowClock.Restart();
            ClearTaboo();

            // ATTEMPT 0 FLIES THE ORIGINAL PLAN, so what the hypotheses have to beat is measured
            // rather than assumed - without it a route hit once could be replaced by one hit twice
            // and nothing would notice.
            //
            // IT FLIES FROM THE FIRST ANCHOR, NOT FROM THE FLOOR, and the comparison stays fair
            // because of what the forward pass already proved: it reached this hit without finding an
            // earlier one, so the stretch between the floor and any anchor is hit-free in the base
            // route AND is re-planned by no hypothesis that starts after it. Identical and empty on
            // every flight, it can be left out of all of them.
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

            var elapsed = _windowClock.Elapsed.TotalMilliseconds;

            // TRIGGER 1 - this flight was hit, so try a different hypothesis. TRIGGER 2 - there are no
            // hypotheses left, or this window has had its share of the clock. The clock matters as
            // much as the count: a window whose every hypothesis is expensive is exactly the one that
            // held the percentage still, and no number of attempts bounds that on its own.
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
            Replan(_windowAnchor, _windowEnd);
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
        private void SaveWindow(WarmWaypoint[] into, WarmReplayCheckpoint[] checks)
        {
            var length = math.min(_windowEnd - _windowFloor + 1, into.Length);
            for (var i = 0; i < length; i++)
            {
                into[i] = _waypoints[_windowFloor + i];
                checks[i] = _checkpoints[_windowFloor + i];
            }
        }

        /// <summary> Puts both back. </summary>
        private void RestoreWindow(WarmWaypoint[] from, WarmReplayCheckpoint[] checks)
        {
            var length = math.min(_windowEnd - _windowFloor + 1, from.Length);
            for (var i = 0; i < length; i++)
            {
                _waypoints[_windowFloor + i] = from[i];
                _checkpoints[_windowFloor + i] = checks[i];
            }
        }

        // A TABOO IS HOW A HYPOTHESIS DIFFERS FROM ITS PREDECESSOR, and it is a PENALTY rather than a
        // ban. Banning the cells around a hit can make a window unsolvable - a corridor the route has
        // to pass through is exactly where a hit happens - and an unsolvable window returns nothing
        // rather than something worse. A penalty the size of a hit means the planner goes around when
        // going around exists and straight through when it does not, which is the same shape every
        // other cost in this file has.

        private void MarkTaboo(in WarmSlot here)
        {
            _tabooCentre = _replay.Position;

            // Wide enough to move the route off the line it was on, and it widens with each attempt
            // for the same reason the window reaches further back: a near miss and a head-on are the
            // same event to the grid, and only the wider berth separates them.
            var cell = WarmMath.CellSize(here.Camera.FullSize, _settings.Resolution);
            _tabooRadius = math.length(cell) * (1 + _windowAttempt);
            _hasTaboo = true;
        }

        private void ClearTaboo()
        {
            _tabooRadius = 0f;
            _hasTaboo = false;
        }

        /// <summary> The plan's cost of standing at a world point in a slot, with whatever taboo the
        /// current hypothesis carries. </summary>
        private float CostAt(int slot, float2 world)
        {
            var cost = _costs[Cell(slot, world)];

            if (_hasTaboo && math.distancesq(world, _tabooCentre) < _tabooRadius * _tabooRadius)
                cost += _settings.HitPenalty;

            return cost;
        }

        /// <summary> Re-traces one window of the route, this time allowed to spend the dash. </summary>
        private void Replan(int from, int to)
        {
            var position = _waypoints[from].Position;
            var slotSeconds = WarmMath.SlotSeconds(_stride, _context.Framerate);

            // How many slots a dash has to be kept apart from the last one. Rounded UP, so the plan
            // can never ask for a dash the cooldown would swallow - a route that assumed a dash it
            // does not get is a route that walks into what it meant to cross.
            var cooldownSlots = slotSeconds <= 0f
                ? int.MaxValue
                : (int)math.ceil(_context.DashCooldown / slotSeconds);

            var lastDashSlot = int.MinValue;

            for (var slot = from; slot < to; slot++)
            {
                var here = _slots[slot];
                var next = _slots[slot + 1];

                var walk = here.ControlsEnabled
                    ? WarmMath.WalkReach(_context.WalkSpeedAt(here), slotSeconds)
                    : 0f;

                var mayDash = _settings.RepairWithDash && here.ControlsEnabled
                                                       && slot - lastDashSlot >= cooldownSlots;

                var dash = mayDash
                    ? WarmMath.DashReach(_context.WalkSpeedAt(here),
                        _context.DashSpeed * _context.SpeedsAt(here).Scale, _context.DashTime,
                        slotSeconds)
                    : 0f;

                var walked = BestStep(position, walk, here, next, slot + 1);
                var walkedCost = CostAt(slot + 1, walked);

                var dashed = mayDash
                    ? BestStep(position, walk, here, next, slot + 1, true, dash)
                    : walked;
                var dashedCost = mayDash ? CostAt(slot + 1, dashed) : float.MaxValue;

                // The dash is spent only when it buys a strictly better rest-of-level. Spending it for
                // a tie would burn the cooldown on nothing and leave the route without it where it
                // mattered.
                var spend = mayDash && dashedCost < walkedCost;
                if (spend) lastDashSlot = slot;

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

            var report = new WarmBakeReport(_stride, _slotCount, _strideRaised, _planHits,
                _verifiedHits, _windowsClosed, _repairPasses, _sweepMs, _planMs, _verifyMs,
                _repairMs);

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
