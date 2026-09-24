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
    //   TRACE  - walk that field forwards from where the avatar stands, turning it into waypoints,
    //            spending the dash where it buys a cheaper cell, then smoothing the staircase that
    //            answering in cells necessarily produces.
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
        private AvatarMovement[] _checkpoints;

        // NOT READONLY ANY MORE, and that is the whole shape of the calibration phase: the stride is
        // resolved from the level's own geometry rather than authored, and everything sized by it -
        // the grids, the costs, the waypoints - is allocated only once it is known.
        private int _stride;
        private int _slotCount;
        private bool _strideRaised;

        private readonly System.Diagnostics.Stopwatch _clock = new();
        private readonly System.Diagnostics.Stopwatch _slice = new();

        // A WINDOW'S BUDGET IS BAKE TIME, NOT WALL TIME, and a stopwatch could not express that. The
        // bake yields the frame every few milliseconds so the loading screen keeps animating, so wall
        // time counts every frame handed back to Unity - and one flight of a 90-slot window is a few
        // hundred rebuilt frames, which at an 8 ms slice is seconds of wall clock for well under a
        // second of work. A 2000 ms wall budget was therefore spent before the FIRST hypothesis ever
        // finished: every window on volcano closed with `0 hypotheses` and kept the route it opened
        // on, hits and all. Accumulating the slices measures what the setting means it to measure.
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

        // COUNTED BECAUSE ITS ABSENCE WAS INVISIBLE. The dash branch was unreachable for the life of
        // this bot and nothing said so - the corpus trace reads the REFLEX bot's dash counter, which
        // on a warm run is a driver nobody asks. A number in the bake line is what makes "the dash is
        // not firing" a fact rather than a suspicion.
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

        // THE CHECKPOINTS TRAVEL WITH THE WAYPOINTS, and forgetting that is a silent corruption. A
        // checkpoint is the replay's state at a slot boundary FOR A PARTICULAR ROUTE; restoring the
        // best flight's waypoints while leaving the last flight's checkpoints behind leaves the two
        // disagreeing, and the next window to anchor inside this one rewinds onto a state that never
        // belonged to the route it is about to fly.
        private AvatarMovement[] _windowBaseChecks;
        private AvatarMovement[] _windowBestChecks;
        private AvatarMovement _windowBestExit;
        private int _windowsClosed;

        // WHERE THE FLIGHTS BEFORE THIS ONE WERE HIT, AND HOW WIDE A BERTH THIS ONE MUST GIVE THEM.
        // A hypothesis that only re-ran the same planner would return the same route; this is what
        // makes the next one a different question.
        //
        // IT USED TO BE ONE MARK, WITH NO SLOT, AND THAT IS WHY MORE HYPOTHESES BOUGHT NOTHING.
        // `MarkTaboo` sat behind `if (!_hasTaboo)`, so a window recorded exactly one point - the
        // first hit of attempt 0 - and `ClearTaboo` ran only when the window opened or closed. So
        // attempts 1 and 2 carried a BIT-IDENTICAL taboo and differed from each other only in how
        // far back the anchor reached. Tripling `MaxRepairPasses` measured as doing nothing at all,
        // on every level, and that is the mechanism: the search was not short of attempts, it was
        // short of new questions.
        //
        // And it had no time coordinate, so one hit penalised that world point in EVERY slot of a
        // window - up to `RepairSlotsBefore * MaxRepairPasses + After` = 210 slots, half a minute of
        // level. On a level whose camera does not move that bans a corridor for its whole length
        // rather than banning a moment in it.
        //
        // Now: several marks, each carrying the slot it happened on, accumulated across the
        // hypotheses of one window and cleared with the window. A mark is still a PENALTY the size
        // of a hit rather than a ban, for the reason the repair header already gives - a corridor
        // the route must pass through is exactly where a hit happens, and banning it outright makes
        // the window unsolvable rather than better.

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

        // THE HEAD SLOT IS BUILT LIKE EVERY OTHER ONE, unlike the reflex bot's ring - which rasterizes
        // its head from the LIVE frame because that frame is exactly what the collision pass is
        // testing this tick. There is no live frame here: the bake runs before the level starts, so
        // every slot including the first is a future one.

        // ONE SUB-SAMPLE PER CALL, not one slot, so the wall-clock budget still bounds a slice. A
        // slot's grid is cleared by its FIRST sub-sample and every later one is rasterized into it
        // without clearing - the grid is an atomic minimum, so what accumulates is the lowest
        // clearance any sampled frame of the slot had. That is a swept volume rather than a snapshot,
        // and it is the difference between a plan that can see a bullet crossing a cell inside one
        // slot and one that cannot.
        //
        // EVERY SUB-SAMPLE IS RASTERIZED IN THE SLOT'S OWN CAMERA, which is the first frame's. A grid
        // is addressed in exactly one camera - the plan turns its own cells back into world points
        // through it - so a later frame's geometry has to be laid over that same frame. The objects
        // are at their true world positions either way; what a moving camera costs is only that
        // something which left the slot's view is not represented, and the avatar is clamped inside
        // that view anyway.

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

            // THE FIRST WAYPOINT IS THE AVATAR'S EXACT POSITION, not its cell centre. Snapping it
            // moved the very first target by up to half a cell - on a wide camera most of a world
            // unit - so the follower's first act was a sprint sideways onto a point nothing had asked
            // it to stand on. Every LATER waypoint is a cell centre, because that is what the plan
            // answers in; smoothing is what takes them off the grid again.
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

                // CostAt rather than the raw field, so a hypothesis carrying a taboo actually steers
                // around it - the taboo has to reach the step that is taken, not only the cost the
                // step is compared by.
                //
                // Plus what the move itself costs, which decides NOTHING except a tie - and a tie is
                // most of an open stretch, where the scan order would otherwise pick one corner of
                // the kernel and the opposite corner a slot later. See WarmMath.StepPenalty.
                var cost = CostAt(nextSlot, point, forgiveHit)
                           + WarmMath.StepPenalty(math.length(point - from), span,
                               _settings.StepBias);
                if (cost >= best) continue;

                best = cost;
                bestPoint = point;
            }

            return bestPoint;
        }

        // SMOOTHING IS A LOOK, AND IT IS NOT ALLOWED TO COST ANYTHING ELSE. The trace answers in
        // cells, so every leg runs along one of eight directions and two slots landing on one cell
        // produce a waypoint pair with no distance between them - which is exactly what a ninety
        // degree turn and a shiver in place look like on screen. Neither is a planning defect; both
        // are the staircase, and the staircase is what this takes off.
        //
        // A CANDIDATE IS ACCEPTED ONLY IF THE COST FIELD SAYS THE REST OF THE LEVEL IS NO WORSE FROM
        // IT, and only if both of its legs stay inside what the avatar can walk in a slot. The first
        // test is what keeps the promise: inside a flat region every neighbour shares one cost-to-end
        // and the point is free to move, while anywhere near a hazard the cheaper cell wins and the
        // point does not move at all. The second is what keeps the route flyable - a smoothed point
        // that shortened one leg by lengthening the other past the reach would produce a target the
        // follower cannot get to in time.

        // TWO PROPOSALS PER WAYPOINT PER PASS, and they answer different halves of the same defect.
        //
        //   THE LAPLACIAN PULL takes the staircase off. The trace answers in cells, so every leg runs
        //   along one of eight directions - which is what a ninety degree turn and a shiver in place
        //   look like on screen.
        //
        //   THE CLEARANCE PUSH takes the route off the obstacle, at SUB-CELL resolution, and it is
        //   the one that makes a coarse grid survivable. The plan inflates the avatar by half a cell
        //   diagonal so a cell centre may stand for its whole cell - on volcano that was an
        //   effective radius of 2.17, measured at the twelve sampling radii that setting once carried
        //   and against the 0.2 hitbox that shipped with them (the hitbox is 0.15 now, and at the
        //   radii it carries today the cap no longer binds at all) - so the grid sees a wall wherever
        //   a human sees a corridor. Reading the field BETWEEN its samples finds the ridge down the middle of that
        //   corridor, which is exactly the line a player takes. See WarmMath.SampleCoord.
        //
        // NEITHER MAY OVERRULE THE PLAN. Both are accepted only when the cost field says the rest of
        // the level is no worse from the new point, and only when both legs stay inside what the
        // avatar can walk in a slot. Inside one cell the cost is constant, so the push is free to
        // slide anywhere within it - which is precisely where the grid is blind and nowhere else.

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

        // ONE DEFINITION OF "HOW FAR A DASHING SLOT GETS", because the trace picks its candidate with
        // it and the smoothing pass then re-checks the leg against it - two spellings of that product
        // is how a route comes to hold a leg the walk that produced it would have rejected. The dash's
        // own travel is AvatarMovement.GetDashReach by construction (DashSpeed * DashTime * scale),
        // clamped here to what fits inside one slot, with the rest of the slot walked.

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

            // A DASHING SLOT HAS A FLOOR AS WELL AS A CEILING, and the floor is the smoothing pass's
            // business alone: the trace never plans a leg under it (see Walk), but a smoothed point
            // that shortened one would leave a dash flag on a leg the game refuses to dash - and the
            // plan already counted that dash's i-frames. Rejecting the candidate keeps the leg the
            // trace verified rather than silently downgrading it to a walk.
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

        // ONE DEFINITION OF "HOW FAT IS THE AVATAR TO THE PLAN", because the cost field was built
        // with it and every question asked about that field has to use the same number. It is the
        // real radius plus the sampling margin - the inflation that lets one cell CENTRE stand for
        // its whole cell - and it is deliberately not what the sub-cell reader below uses.

        /// <summary> The radius the cost field was relaxed against, in a slot. </summary>
        private float PlanRadius(int slot)
        {
            var radius = math.max(_context.RadiusAt(_slots[slot]), 0f);
            return radius + ReflexMath.SamplingMargin(_slots[slot].Camera.FullSize,
                _settings.Resolution, _settings.SamplingMarginRadii * radius);
        }


        // WHAT THE FINISHED ROUTE ACTUALLY STANDS IN AND CROSSES, measured rather than hoped for.
        // It reads the grids that are still in memory and changes nothing; the whole point is to
        // decide, from one corpus run, whether the plan's optimism lives in where the route STOPS
        // or in how it GETS there - and those have entirely different fixes.
        //
        // A LEG IS CHARGED THE WAY THE DP DOES NOT CHARGE IT. The reach kernel is one cell
        // diagonal, so a step is either orthogonal or diagonal; a diagonal one passes through the
        // two cells that share its corner, and neither is read by `BestNext`, which asks only about
        // the cell it leaves and the cell it lands on. A leg counts here when both of its ENDS are
        // clear and one of those shared cells is not - i.e. exactly the case the cost field cannot
        // express.
        //
        // A dash leg is skipped only while the dash's OWN i-frames cover the whole slot: crossing on
        // protection the route is entitled to use may not be charged, and a window that lapses inside
        // the slot it opened in is protection the route never had. See DashCoversSlot.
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

                // A DASHED LEG IS FREE ONLY WHILE ITS OWN i-FRAMES LAST, and skipping every one of
                // them outright stopped being true when the floor under a dash fell to one world
                // unit of reach: the plan now spends dashes whose scaled window does not reach the
                // end of the slot they are spent in. Such a leg's corner cut is charged like a
                // walk's, which is the direction a DIAGNOSTIC has to fail in - this counter is read
                // as evidence for whether a crossing cost is worth building, and over-claiming what
                // the dash covers would argue against building one on strength it never had.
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

        // THE ONLY REASON THIS BOT MAY CLAIM ANYTHING ABOUT DAMAGE. Everything before it reasons about
        // a grid whose cells are several times wider than the avatar; this replays the route through
        // AvatarMovement - the same function the player's own avatar is moved by - and asks the same
        // narrowphase the damage path asks. A hit here is ground truth.
        //
        // A HIT IS AN EVENT WITH A DURATION, AND GETTING THAT WRONG COST THE REPAIR PASS ITS WHOLE
        // BUDGET. GameCycleService.ProcessDamage takes one life and then BLOCKS damage for
        // AvatarRules.DamageTimeout - a whole second - so a level that parks the avatar inside a wall
        // for a second and a half costs one life, not ninety. The replay counted every frame of every
        // overlap, so it reported 25 to 31 hits on volcano where the run took 3, and the windows spent
        // their hypotheses on phantoms. It now blocks exactly as the game blocks, and it reproduces
        // the shove as well: AvatarController.Damage throws the avatar away from the collision point
        // for damageTime, answering no input, so a replay that kept following the route through that
        // was measuring a position the game will never be in.
        //
        // ONE THING IT KNOWINGLY DOES NOT REPRODUCE, stated rather than hidden: IT STEPS AT THE
        // LEVEL'S FRAMERATE, not at the display's. A player at 165 fps takes smaller steps towards the
        // same targets, and the chase converges rather than diverging, so the positions agree to well
        // under the avatar's own radius - but they are not identical, and this is the reason "zero
        // damage" is qualified as "to within measurement error".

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

            // THE POSITION IS TESTED BEFORE IT IS STEPPED, BECAUSE THAT IS WHAT THE GAME DOES, and
            // getting this backwards is why the verifier and the run disagreed in BOTH directions.
            //
            // The game's tick, read off LevelPlayer.Simulate and GameAvatarService.OnLevelSimulated:
            // Simulate(N) builds the geometry of frame N and immediately calls ForceUpdateData, which
            // collides the CircleData ALREADY STORED - and that circle was written at the end of the
            // previous tick, by UpdateOverlap, from the position the avatar stepped to on frame N-1.
            // Only afterwards does OnLevelSimulated drive the avatar to its frame-N position and
            // store the new circle. So the game always tests a position against geometry ONE FRAME
            // NEWER than it.
            //
            // The verifier used to build frame N, step to position N, and collide the two together -
            // in sync, which reads like the more correct thing and is not the thing being verified.
            // At 60 fps that is 0.167 world units of walking and 0.833 of dashing or knockback -
            // the two share a speed - against an avatar radius of 0.15: between one and five whole
            // hitboxes. Every contact
            // decided at the margin turns on which frame's geometry was asked, and the SIGN depends
            // on whether the hazard was closing or leaving - which is exactly why the corpus showed
            // the verifier finding MORE hits than the run took on two levels and FEWER on a third.
            //
            // Damage lands before the step here too, again as the game has it: AvatarController
            // .Damage is called from inside Simulate, and the knockback it starts is spent by the
            // step that follows in the same tick.
            //
            // WHAT IS STILL ONE FRAME OFF, stated rather than hidden: the game also decides the
            // RADIUS - zero while i-framed - at the end of the previous tick, while these gates are
            // evaluated with this frame's clock. That is a fraction of a frame at a window boundary
            // and can only matter for a hit landing on the exact tick a dash's invulnerability opens
            // or closes; the position error above was up to four hitboxes.

            // THE THREE GATES THE GAME ITSELF APPLIES, in the same order and for the same reasons.
            // A hidden avatar has no radius; a dashing one has its radius zeroed by
            // GameAvatarService; and one inside its damage timeout has the collision IGNORED by
            // GameCycleService rather than merely survived.
            var radius = _context.RadiusAt(here);
            if (radius > 0f && !_replay.InInvulnerability(time, AvatarRules.DashInvulnerabilityTime)
                            && !_replay.DamageBlocked(time))
            {
                var hit = OverlapDetectionProvider.CollideShapes(_replay.Position, radius,
                    ref state, ref _scratch);

                if (hit.IsCollided)
                {
                    // Aimed exactly as AvatarController.Damage aims it - away from the collision
                    // point, captured once rather than re-aimed per frame, since a shove that chased
                    // its source would become a pursuit and the source is ordinary level content that
                    // may be gone a frame later.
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

            // A ROLLED-BACK PERCENTAGE IS THE HONEST READING, and the monotonic one this replaced was
            // the worse of the two mistakes. Clamping it forward made a window being re-flown look
            // like a bake that had stopped dead - the number sat still for as long as the hypotheses
            // took, which on a dense level is tens of seconds. Letting it walk backwards says what is
            // actually happening: this stretch is being tried again, further back each time.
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

            // THE RUN OPENS WITH AN ARRIVAL THE AVATAR CANNOT STEER THROUGH, and the replay has to
            // sit through it or it is verifying a route from a frame the game never plays.
            // AvatarController refuses BOTH the steering and the dash while its presence ramp runs
            // (AvatarRules.SpawnTime, 0.3 s from the level starting), so a replay that walked those
            // frames left the real avatar behind by everything the route covers in them - and then
            // certified the rest of the level against a position the game reaches late or not at
            // all, since a route running at walking speed is never caught up with.
            //
            // Only the START is modelled. A checkpoint respawn opens another ramp, and the bake
            // plans ONE clean pass rather than a run with deaths in it - there is no respawn in a
            // route for the same reason there is no life count in one.
            //
            // The hit counting is deliberately NOT gated on it, even though the ramp is invulnerable
            // too: the ramp is real SECONDS while this clock is the level's, so the two only agree
            // at speed 1, and counting a hit the game would have ignored is the under-claiming
            // direction this whole pass is required to fail in.
            var steerable = here.ControlsEnabled && time >= AvatarRules.SpawnTime;

            // THE DASH IS LAUNCHED HERE OR THE VERIFICATION IS OF A DIFFERENT ROUTE. The repair pass
            // plans around crossing something with i-frames; a replay that walked those slots instead
            // would report the hit the dash exists to avoid, and the repair would go round again
            // chasing a route it already had. The cooldown is asked exactly as the avatar asks it, so
            // a dash the game would swallow is swallowed here too.
            if (steerable && IsDashingAt(_verifyFrame)
                          && !_replay.InDash(time)
                          && _replay.CanDash(time))
            {
                // THE SAME QUESTION THE GAME ASKS, THROUGH THE SAME METHOD. A route point nearer than
                // MinDashFraction of the reach is not dashable at all, and one nearer than the full
                // reach is a SHORTER dash - shorter i-frames and a shorter cooldown with it. A
                // verifier that launched a full dash where the game would launch a third of one would
                // certify a crossing the game cannot make.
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

            // THE SECOND HALF OF THE COOLDOWN, AND LEAVING IT OUT WOULD STOP THE REPLAY DASHING AFTER
            // ITS FIRST ONE. A dash is released by the cooldown AND by a frame having been sampled
            // while touchable since the last one (AvatarMovement.ExposedSinceDash), which is what
            // makes the gap between the i-frames and the cooldown survive a low frame rate. The game
            // counts that frame inside AvatarController.UpdateAvatar, immediately after the same
            // Step and with the same window, so this sits in the same place for the same reason.
            //
            // IT IS COUNTED PER VERIFIED FRAME, so a coarse VerifyStride counts fewer of them than
            // the game will - the plan then believes the dash returns no sooner than it really does,
            // which is the under-claiming direction this whole pass is required to fail in.
            // THE GAME CLAMPS THE AVATAR INTO THE CAMERA EVERY FRAME AND THE REPLAY DID NOT, so the
            // two drifted apart exactly where the drift is largest. `AvatarMovement` deliberately
            // does not contain the clamp - its own header says so, and `BaseAvatarService
            // .ClampToCameraView` is where it lives - which means a replay built on `AvatarMovement`
            // has to add it back or it is simulating an avatar the game cannot produce.
            //
            // The scale is not cosmetic: a knockback runs at `AvatarRules.KnockoutSpeed` (50) for
            // `DamageTime` (0.2 s), i.e. TEN world units - a whole screen height. The game spends
            // that against the frame
            // border; the replay flew the whole of it, and then walked back to the route from a
            // point the avatar could never have been at, for the whole second of `DamageTimeout`
            // during which it asks the narrowphase nothing.
            //
            // The camera is THIS FRAME's, not the slot's - the game reads the frame it is on - and
            // the radius is the REAL one rather than the i-frame zero: an untouchable avatar is
            // still bounded by the frame, which is the same distinction GameAvatarService draws.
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

        // A HIT OPENS A WINDOW, AND THE WINDOW IS FLOWN SEVERAL WAYS BEFORE THE BEST ONE IS KEPT.
        //
        // The version this replaced re-planned on the first hit and rewound - which sounds the same
        // and is not, for two reasons that both showed up as the loading screen sitting at one
        // percentage for half a minute:
        //
        //   IT RE-RAN THE SAME COMPUTATION. The walk is deterministic, so a second attempt over
        //   the same window produced the same route, and a third produced it again. Three attempts,
        //   one answer, three times the cost. A retry is only worth anything if it asks a DIFFERENT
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
        // THE DASH IS AVAILABLE HERE TOO, and it used to be available ONLY here - which meant a
        // route the plan got right the first time never dashed at all. See Walk: both the first trace
        // and every hypothesis spend it the same way, against the same walk-only cost field.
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
            _windowWorkMs = 0d;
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

            var elapsed = _windowWorkMs;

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

        // A TABOO IS HOW A HYPOTHESIS DIFFERS FROM ITS PREDECESSOR, and it is a PENALTY rather than a
        // ban. Banning the cells around a hit can make a window unsolvable - a corridor the route has
        // to pass through is exactly where a hit happens - and an unsolvable window returns nothing
        // rather than something worse. A penalty the size of a hit means the planner goes around when
        // going around exists and straight through when it does not, which is the same shape every
        // other cost in this file has.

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

            // ONE HIT'S WORTH, NOT THE WHOLE COST. The field is cost-to-END, so it may carry hits
            // from anywhere in the rest of the level; the i-frames cover the crossing being made
            // right now, and nothing else. Subtracting the penalty for this cell is what "this
            // particular hit does not count" means arithmetically, and it leaves every later hit in
            // the number exactly as it was - which is what stops a dash buying a route that is worse
            // once the window closes.
            if (forgiveHit && IsLethalCell(slot, world)) cost -= _settings.HitPenalty;

            return cost;
        }

        // ONE FORWARD WALK, USED BY BOTH THE FIRST TRACE AND EVERY REPAIR HYPOTHESIS. It was two,
        // and the difference between them was the whole of point one: the trace could not dash, so a
        // route that was never hit never dashed at all - the dash existed only as an answer to a
        // verified hit, which on a level the plan gets right the first time is never. A bot promised
        // to use everything it has to avoid damage may not keep a tool in reserve for a failure.
        //
        // THE COST FIELD IS STILL WALK-ONLY, and that is what keeps this honest rather than
        // optimistic. The backward relaxation cannot model a cooldown - a cooldown is a state
        // dimension and multiplying every layer of a whole-level DP by it is exactly the memory this
        // design cannot afford - so a dash here is taken OPPORTUNISTICALLY against a plan that
        // assumed none: it is spent only where the cell it reaches is strictly cheaper than the one
        // walking reaches, which can only ever improve on the field the plan was measured against.
        //
        // THE COOLDOWN IS ROUNDED UP so the plan can never ask for a dash the game would swallow. A
        // route that assumed a dash it does not get is a route that walks into what it meant to
        // cross, which is worse than never having dashed.

        // THE DASH IS SPENT ON THE HARD PLACES AND NOWHERE ELSE, and that is a change of criterion
        // rather than of degree. It used to be spent whenever dashing reached a cheaper cell than
        // walking, which is a comfort trade - so on a corpus level the bot either burned the cooldown
        // on nothing or, as measured, never dashed at all. Neither is what the dash is for.
        //
        // WHAT IT IS FOR IS THE i-FRAMES. For dashInvulnerabilityTime the avatar cannot be hit, so a
        // stretch the plan calls lethal costs the route NOTHING to cross - and the shipped numbers
        // make that enormous: 0.3 s of invulnerability against a 0.133 s slot on volcano, and a reach
        // of 6.65 world units against 1.33 walking. The verifier has honoured i-frames since the
        // first version; only the planner never asked for them.
        //
        // BOTH HALVES ARE NOW SCALED BY THE DASH ACTUALLY PLANNED. A dash is one shape times
        // AvatarMovement.DashFraction, so a leg shorter than the full reach buys proportionally
        // shorter i-frames and a leg under AvatarRules.MinDashFraction of it buys no dash at all.
        // Both are asked through AvatarMovement's own methods rather than restated here.
        //
        // So the rule is: if the walk is about to be hit and the dash is up, dash - and while the
        // window is open, judge every candidate by where it LEAVES the route rather than by what it
        // crosses (CostAt's forgiveHit). The cooldown is scalar state in a forward walk, which is the
        // whole reason this can live here and not in the backward relaxation.
        //
        // IT CANNOT MAKE THINGS WORSE ON PURPOSE: the dash is taken only when the forgiven cost beats
        // what walking into the hit would cost, so a dash that would land somewhere worse is not
        // taken and the cooldown is kept for the next hard place.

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

            // THE COOLDOWN IS THE FULL CONSTANT WHILE THE i-FRAMES ARE PER DASH, and the asymmetry is
            // the under-claiming direction rather than an oversight. Both windows scale with
            // AvatarMovement.DashFraction, so a short dash comes back SOONER than this asks for - a
            // plan built on the full cooldown can only ever skip a dash the game would have allowed,
            // which costs reach. The i-frames go the other way: claiming the full window for a third
            // of a dash crosses a lethal stretch on protection that lapses halfway, so that one is
            // resolved from the fraction of the dash actually planned, below.
            var cooldownSlots = WarmMath.CooldownSlots(AvatarRules.DashCooldown, slotSeconds);

            // A FLAG RATHER THAN A SENTINEL SLOT, and the sentinel is why this bot never dashed once
            // in a whole corpus run. `lastDashSlot` started at int.MinValue and the guard read
            // `slot - lastDashSlot >= cooldownSlots` - which for slot 0 is `0 - int.MinValue`, an
            // int32 overflow that wraps straight back to int.MinValue. The comparison is then false
            // for every slot, `mayDash` never goes true, and the branch that spends the dash is
            // unreachable by arithmetic. Nothing reported it: a bot that never dashes looks exactly
            // like a bot that never needs to.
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

                    // THE SAME QUESTION THE GAME ASKS, THROUGH THE SAME METHOD, and the planner has to
                    // ask it too or it plans a dash that is never launched. A leg shorter than
                    // AvatarRules.MinDashFraction of the reach is refused outright by
                    // AvatarController and by the verifier alike - so the candidate was chosen with
                    // the hit FORGIVEN and would then be walked into at full cost. Refusing the spend
                    // here drops back to `walked`, which was chosen without that forgiveness.
                    fraction = AvatarMovement.ResolveDashFraction(math.length(dashed - position),
                        AvatarMovement.GetDashReach(_context.SpeedsAt(here).Scale));

                    spend = fraction > 0f && CostAt(slot + 1, dashed, true) < walkedCost;
                }

                if (spend)
                {
                    lastDashSlot = slot;
                    hasDashed = true;

                    // THE WINDOW IS THIS DASH'S, NOT THE CONSTANT'S. A leg of a third of the reach
                    // buys a third of the i-frames, and on a stride where the full window covers two
                    // slots that one covers none - which is the honest answer and the one the
                    // verifier will produce when it replays this slot.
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