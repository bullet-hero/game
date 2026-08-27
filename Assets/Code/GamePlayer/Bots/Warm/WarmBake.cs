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
    // Four phases, run in order, each one sliced across frames so the loading screen keeps animating
    // and the player keeps a way out:
    //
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

        private readonly WarmWaypoint[] _waypoints;
        private readonly WarmReplayCheckpoint[] _checkpoints;

        private readonly int _stride;
        private readonly int _slotCount;
        private readonly bool _strideRaised;

        private readonly System.Diagnostics.Stopwatch _clock = new();
        private readonly System.Diagnostics.Stopwatch _slice = new();

        /// <summary> How many distinct windows the repair pass may work on before the bake keeps
        /// what it has. Multiplies MaxRepairPasses into the global ceiling. </summary>
        private const int MaxRepairWindows = 64;

        private WarmPhase _phase = WarmPhase.Sweep;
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
        private int _repairAnchorSlot = -1;
        private int _repairAttempts;

        public WarmBake(LevelPlayerSettings playerSettings, in WarmRuntimeSettings settings,
            in WarmBakeContext context, FrameCapacities capacities)
        {
            _playerSettings = playerSettings;
            _settings = settings;
            _context = context;
            _builder = new LevelFrameStateBuilder(playerSettings);

            _scratch = new LevelFrameState(playerSettings.Resolve(capacities));

            var cells = settings.CellCount;
            _stride = WarmMath.ResolveStride(context.FrameDuration, cells, settings.PreferredStride,
                settings.MaxMemoryMb);
            _strideRaised = _stride > settings.PreferredStride;
            _slotCount = WarmMath.SlotCount(context.FrameDuration, _stride);

            _grids = new NativeArray<int>(math.max(_slotCount * cells, 1), Allocator.Persistent);
            _costs = new NativeArray<float>(math.max(_slotCount * cells, 1), Allocator.Persistent);
            _slots = new NativeArray<WarmSlot>(math.max(_slotCount, 1), Allocator.Persistent);
            _work = new NativeArray<long>(4, Allocator.Persistent);

            _waypoints = new WarmWaypoint[math.max(_slotCount, 0)];
            _checkpoints = new WarmReplayCheckpoint[math.max(_slotCount, 0)];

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
            if (!_scratch.Initialized || !state.Initialized || _slotCount <= 0)
            {
                Finish();
                return false;
            }

            _slice.Restart();

            do
            {
                switch (_phase)
                {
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
            Progress = 0.55f * _sweepSlot / _slotCount;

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

            var cells = _settings.CellCount;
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

                position = BestStep(position, reach, here, next, (slot + 1) * cells);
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
            int nextBase, bool allowDash = false, float dashReach = 0f)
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
                var cost = _costs[nextBase + ReflexMath.CellIndex(cell, _settings.Resolution)];
                if (cost >= best) continue;

                best = cost;
                bestPoint = WarmMath.CellToWorld(cell, _settings.Resolution, next.Camera);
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
                _phase = WarmPhase.Done;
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
                    // A repair has already REWOUND the playhead to the window it re-planned, so
                    // returning here is what stops the advance below undoing it by a stride.
                    if (TryRepair(slot)) return;

                    _verifiedHits++;
                }
            }

            _verifyFrame += _settings.VerifyStride;

            // MONOTONIC ON PURPOSE. A repair rewinds the playhead by up to RepairSlotsBefore, and a
            // percentage that walked backwards on screen would read as the bake having gone wrong -
            // which is precisely the moment it is doing the most useful work it does.
            Progress = math.max(Progress,
                0.6f + 0.4f * math.saturate(_verifyFrame / (float)_context.FrameDuration));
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

        // A HIT IS ANSWERED LOCALLY AND THE REPLAY REWINDS TO WHERE THE ANSWER STARTS, which is what
        // makes this a single forward pass with backtracking rather than a second whole-level pass.
        // Only the window that changed is re-flown, and only the frames after the window's own start
        // are re-built.
        //
        // THE DASH IS SPENT HERE AND NOWHERE ELSE. A dash has a cooldown; a cooldown is a state
        // dimension; multiplying every layer of a whole-level DP by it is exactly the memory this
        // design cannot afford. A window a few hundred slots wide can pay for it, and it is where the
        // dash is actually worth having - crossing the one thing the walk could not get around.
        //
        // GIVING UP IS AN OUTCOME, NOT A FAILURE. After MaxRepairPasses the hit is counted and the
        // replay walks on. The bot still plays the route; the report says how many times it expects to
        // be touched, and the player is told. That is the whole of decision 1 in the plan: zero damage
        // is the objective, not the launch condition.

        private bool TryRepair(int slot)
        {
            if (_settings.MaxRepairPasses <= 0) return false;

            // A GLOBAL CEILING AS WELL AS A PER-WINDOW ONE, because the per-window counter resets
            // whenever the anchor moves - and two hits a few slots apart can move it back and forth
            // between them forever, each one looking like a fresh window to the other. The budget is
            // generous enough that no honest level reaches it and finite enough that a pathological
            // one still finishes its bake.
            if (_repairPasses >= _settings.MaxRepairPasses * MaxRepairWindows) return false;

            var anchor = math.max(slot - _settings.RepairSlotsBefore, 0);

            if (_repairAnchorSlot == anchor)
            {
                if (_repairAttempts >= _settings.MaxRepairPasses) return false;
            }
            else
            {
                _repairAnchorSlot = anchor;
                _repairAttempts = 0;
            }

            _repairAttempts++;
            _repairPasses++;

            _clock.Restart();
            Replan(anchor, math.min(slot + _settings.RepairSlotsAfter, _slotCount - 1));
            _repairMs += _clock.Elapsed.TotalMilliseconds;

            // Rewind to where the new plan starts. The checkpoint is the replay's own state at that
            // slot boundary, so nothing before the window is re-flown and nothing after it is trusted.
            _replay = _checkpoints[anchor];
            _verifyFrame = WarmMath.SlotToFrame(anchor, _stride);
            return true;
        }

        /// <summary> Re-traces one window of the route, this time allowed to spend the dash. </summary>
        private void Replan(int from, int to)
        {
            var cells = _settings.CellCount;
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

                var walked = BestStep(position, walk, here, next, (slot + 1) * cells);
                var walkedCost = _costs[Cell(slot + 1, walked)];

                var dashed = mayDash
                    ? BestStep(position, walk, here, next, (slot + 1) * cells, true, dash)
                    : walked;
                var dashedCost = mayDash ? _costs[Cell(slot + 1, dashed)] : float.MaxValue;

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
                _verifiedHits, _repairPasses, _sweepMs, _planMs, _verifyMs, _repairMs);

            Result = _waypoints.Length == 0
                ? null
                : new WarmRoute(_waypoints, _stride, _context.Key, report);
        }

        private enum WarmPhase
        {
            Sweep = 0,
            Plan = 1,
            Trace = 2,
            Verify = 3,
            Done = 4,
        }
    }
}
