using System;
using BH.Core;
using BH.Core.Models;
using BH.GamePlayer.Bots.Reflex.Jobs;
using BH.GamePlayer.Bots.Reflex.Models;
using BH.GamePlayer.Jobs;
using BH.GamePlayer.Models;
using BH.GamePlayer.Utils;
using BH.SDK;
using BH.SDK.Rules;
using BH.Shared;
using BH.SDK.Transforms;
using BH.Shared.Utils;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace BH.GamePlayer.Bots.Reflex
{
    // THE REFLEX BOT's whole view of the future, and the one piece of it that costs anything.
    //
    // It is a ring of GRIDS, not of frame states, and that distinction is the design. A
    // LevelFrameState is every per-frame buffer at the level's own capacity, so K of them is K times
    // the working set of the entire simulation; K clearance grids is a few hundred kilobytes. One
    // scratch frame state is unavoidable - a Build has to write somewhere - and K is not.
    //
    // Nothing in the simulation core knows this type exists. LevelPlayer.Simulate is untouched, the
    // scratch is built into with a builder of this class's own, and the whole feature is removed by
    // deleting the Bots/Reflex folder plus ReflexBotDriver. That separability is a requirement, not a
    // nicety: the editor simulates while paused, so a lookahead folded into Simulate would cost a
    // Build per frame for a bot that is switched off.
    //
    // MEMORY IS TAKEN LAZILY AND NEVER GIVEN BACK. Once a session has switched the bot on, the ring
    // and the scratch live until this object is disposed - a level stop only invalidates. Paying the
    // allocation again on the next toggle, the next level or an Editor -> Game round trip is the
    // thing being avoided; the session's peak footprint is the accepted price.

    /// <summary>
    /// A rolling window of future clearance grids, and the decision made out of it.
    /// </summary>
    public sealed class ReflexLookahead : IDisposable
    {
        private readonly LevelPlayerSettings _playerSettings;
        private readonly ReflexRuntimeSettings _settings;
        private readonly LevelFrameStateBuilder _builder;

        private LevelFrameState _scratch;

        private NativeArray<int> _ring;
        private NativeArray<ReflexSlotMap> _slots;

        // THE CAMERA EACH PHYSICAL SLOT WAS RASTERIZED IN, and it is indexed PHYSICALLY on purpose -
        // that is the only index a roll does not move. A grid stays in the cell range it was written
        // to; what changes is which logical slot points at it, so a camera kept per logical slot goes
        // stale the moment the ring rotates. Managed rather than native: nothing but this class ever
        // reads it, and no job does.
        private readonly RectTransform2D[] _slotCameras;
        private NativeArray<float> _collapsed;
        private NativeArray<int> _firstHit;

        // The route wave's outputs plus its own scratch. Allocated once with everything else and never
        // freed, the same discipline the ring follows - a Dijkstra that allocated per tick would cost
        // far more than the search itself.
        private NativeArray<float> _routeCost;
        private NativeArray<float> _routeDistance;
        private NativeArray<int> _routeFrom;
        private NativeArray<float> _routeScratchCost;
        private NativeArray<float> _routeScratchDistance;
        private NativeArray<int> _routeScratchFrom;
        private NativeArray<int> _routeHeap;
        private NativeArray<int> _routeHeapIndex;

        // The narrowphase's points and answers, allocated once like everything else here.
        private NativeArray<float2> _probePoints;
        private NativeArray<bool> _probeBlocked;
        private double _probeMs;

        // A DEFLECTION IS HELD, and that is not a nicety - it is what stops it oscillating. The grid
        // keeps pointing the same way every tick, so a one-tick override is re-applied every tick and
        // alternates between whichever two headings tie; measured on weathergirl as the bot crabbing
        // sideways forever, 56% down to 13%. Held for a few ticks it becomes a commitment the bot can
        // actually get somewhere with, and the grid resumes as soon as the way is clear again.
        private float2 _deflected;
        private int _deflectTicks;
        private NativeReference<ReflexDecision> _decision;

        private ReflexRingKey _key;

        /// <summary> Physical ring index the logical head slot currently sits at. The ring rotates
        /// rather than shifting - a shift would copy the whole window every tick. </summary>
        private int _head;

        private RectTransform2D _headCamera;
        private float _secondsPerSlot;

        private float2 _lastTarget;
        private bool _hasLastTarget;
        private float2 _wander;

        // Measured rather than estimated, because the honest answer to "what does the bot cost" is
        // split three ways and only one of the three is obvious. Cheap: one Stopwatch tick per phase.
        private readonly System.Diagnostics.Stopwatch _clock = new();
        private double _buildMs;
        private double _rasterizeMs;

        // THE MEASURE AN OPTIMISATION IS ACTUALLY JUDGED ON - see RasterizeClearanceGridJob.Work for
        // why milliseconds could not be. Allocated once with everything else and never freed.
        private NativeArray<long> _work;
        private double _decideMs;

        public ReflexLookahead(LevelPlayerSettings playerSettings, in ReflexRuntimeSettings settings,
            FrameCapacities capacities)
        {
            _playerSettings = playerSettings;
            _settings = settings;
            _builder = new LevelFrameStateBuilder(playerSettings);

            _scratch = new LevelFrameState(playerSettings.Resolve(capacities));

            _ring = new NativeArray<int>(settings.RingCellCount, Allocator.Persistent);
            _slots = new NativeArray<ReflexSlotMap>(settings.RingSlots, Allocator.Persistent);
            _slotCameras = new RectTransform2D[settings.RingSlots];
            _collapsed = new NativeArray<float>(settings.CellCount, Allocator.Persistent);
            _firstHit = new NativeArray<int>(settings.CellCount, Allocator.Persistent);
            _routeCost = new NativeArray<float>(settings.CellCount, Allocator.Persistent);
            _routeDistance = new NativeArray<float>(settings.CellCount, Allocator.Persistent);
            _routeFrom = new NativeArray<int>(settings.CellCount, Allocator.Persistent);
            _routeScratchCost = new NativeArray<float>(settings.CellCount, Allocator.Persistent);
            _routeScratchDistance = new NativeArray<float>(settings.CellCount, Allocator.Persistent);
            _routeScratchFrom = new NativeArray<int>(settings.CellCount, Allocator.Persistent);
            _routeHeap = new NativeArray<int>(settings.CellCount, Allocator.Persistent);
            _routeHeapIndex = new NativeArray<int>(settings.CellCount, Allocator.Persistent);
            _probePoints = new NativeArray<float2>(math.max(settings.ProbeCount, 1),
                Allocator.Persistent);
            _probeBlocked = new NativeArray<bool>(math.max(settings.ProbeCount, 1),
                Allocator.Persistent);
            _decision = new NativeReference<ReflexDecision>(Allocator.Persistent);

            _key = ReflexRingKey.Invalid;
        }

        /// <summary> How many slots of the window currently hold real data. </summary>
        public int ValidSlots { get; private set; }

        /// <summary> The level is paused, so the head slot is the only slot there is. </summary>
        public bool IsFrozen => _key.IsFrozen;

        // Frozen counts as WARM, and that is the whole reason the two are separate questions. The
        // horizon is full - there is simply none of it, because a stopped level has no future
        // distinct from its present. Answering "cold" here would forbid the bot from ever dashing on
        // a paused level, which is exactly the case where a dash is provably safe to plan.

        /// <summary> Is the horizon behind the current decision full? </summary>
        public bool IsHorizonFull => IsFrozen ? ValidSlots >= 1 : ValidSlots >= _settings.RingSlots;

        /// <summary> The collapsed grid, for the editor's debug overlay. Read only; it is rewritten
        /// by the next <see cref="TryDecide"/>. </summary>
        public NativeArray<float> CollapsedGrid => _collapsed;

        public int2 Resolution => _settings.Resolution;

        /// <summary> What the grid's clearance saturates at - read back rather than restated,
        /// so a debug view normalizing against it cannot drift from the bot's own tuning. </summary>
        public float InfluenceRadius => _settings.InfluenceRadius;

        /// <summary> Milliseconds the last tick spent building future frames - the dominant cost, and
        /// the one that is a whole second simulation rather than anything this class does. </summary>
        public double BuildMs => _buildMs;

        /// <summary> Milliseconds the last tick spent turning frames into grids. </summary>
        public double RasterizeMs => _rasterizeMs;

        /// <summary> Cells the rasterizer entered last tick - deterministic, unlike the milliseconds
        /// beside it. </summary>
        public long RasterCells => _work.IsCreated ? _work[0] : 0L;

        /// <summary> Closest-point solves it paid for last tick. </summary>
        public long RasterSolves => _work.IsCreated ? _work[1] : 0L;

        /// <summary> Shapes that survived the four guards last tick. </summary>
        public long RasterShapes => _work.IsCreated ? _work[2] : 0L;

        /// <summary> CompareExchange attempts lost to another worker - the cost of contention, which
        /// no count of WORK can show. </summary>
        public long RasterRetries => _work.IsCreated ? _work[3] : 0L;

        /// <summary> Job indices dispatched last tick, live or not. A parallel job pays for its whole
        /// index space, and the shape space is a partitioned one with dead slots in the middle. </summary>
        public long RasterScheduled { get; private set; }

        /// <summary> Milliseconds the last tick spent collapsing the window and choosing. </summary>
        public double DecideMs => _decideMs;

        /// <summary> What the exact narrowphase cost this tick. </summary>
        public double ProbeMs => _probeMs;

        /// <summary> How many points it tested. </summary>
        public int ProbeCount => _settings.ProbeCount;

        /// <summary> How often it had to overrule the grid - the honest measure of how coarse the grid
        /// is for this level. </summary>
        public int ProbeDeflections { get; private set; }

        /// <summary> Whether the avatar is, exactly and right now, inside something. Ground truth,
        /// unlike the field's own cell reading. </summary>
        public bool ProbeInside { get; private set; }

        /// <summary> How many future frames the last tick actually built. </summary>
        public int LastBuilds { get; private set; }

        /// <summary> The stride the ring is currently walking the level with, signed. </summary>
        public int Stride => _key.Stride;

        /// <summary> The camera the collapsed grid is addressed in. </summary>
        public RectTransform2D GridCamera => _headCamera;

        /// <summary> Drops the window without giving its memory back - a level stop, a level swap, an
        /// edit. The next Advance re-anchors and starts refilling. </summary>
        public void Invalidate()
        {
            _key = ReflexRingKey.Invalid;
            ValidSlots = 0;
            _hasLastTarget = false;
        }

        /// <summary> Grows the scratch frame state to match the live one. Never shrinks: following
        /// LevelPlayer.ResetCapacity down would make the next level pay for the growth again, and a
        /// scratch larger than the frame costs nothing but the memory already taken. </summary>
        public void EnsureCapacity(FrameCapacities capacities)
        {
            if (!_scratch.Initialized) return;
            if (_scratch.EnsureCapacity(_playerSettings.Resolve(capacities)).Any) Invalidate();
        }

        /// <summary>
        /// Rolls the window onto this tick and builds what it can afford. Returns how many future
        /// frames were actually built.
        /// </summary>
        public int Advance(ref LevelState state, ref LevelFrameState live, in ReflexTickContext tick)
        {
            if (!_scratch.Initialized || !live.Initialized || !state.Initialized) return 0;

            var stride = ReflexMath.ResolveStride(_settings.HorizonSeconds, tick.Framerate, tick.Speed,
                _settings.RingSlots);

            if (!TryRoll(stride, tick)) Reanchor(stride, tick);

            _headCamera = live.FrameInstances.CameraTransform;
            // THE LEVEL'S OWN CLOCK, never the session's. GameData.PlayerTime accumulates from the
            // moment the root booted, so it carries however long the level took to LOAD - and the
            // drift's phase carried it too, which made two runs of the same build on the same level
            // drift differently and diverge within two seconds. Read off the level frame it is
            // exactly what every other random draw in this project is: addressed by content rather
            // than drawn from a sequence, and the same at the same frame forever.
            _wander = ReflexMath.WanderDirection(tick.Seed,
                FrameUtils.ToTime(tick.Frame, tick.Framerate), _settings.WanderPeriod);
            _secondsPerSlot = ReflexMath.SlotAheadSeconds(1, _key.Stride, tick.Framerate, tick.Speed);

            // The head slot is rasterized from the LIVE frame rather than built: it costs no Build,
            // it is by construction exactly what the collision pass is testing this tick, and it
            // removes a whole class of "the head went stale by one frame" bugs.
            _buildMs = 0d;
            _rasterizeMs = 0d;
            ResetWork();

            RasterizeSlot(0, _headCamera, ref state, ref live);
            ValidSlots = math.max(ValidSlots, 1);

            LastBuilds = BuildTail(ref state, tick);

            // LAST, AND OVER THE WHOLE WINDOW - see RefreshSlotMaps for why a slot cannot keep the
            // map it was written with.
            RefreshSlotMaps();
            return LastBuilds;
        }

        /// <summary>
        /// Collapses the window and picks where to stand. Call after <see cref="Advance"/>.
        /// </summary>
        public bool TryDecide(ref LevelState state, ref LevelFrameState live,
            in ReflexFrameContext frame, out ReflexDecision decision)
        {
            decision = ReflexDecision.None;
            if (ValidSlots <= 0 || !ReflexMath.IsUsableCamera(_headCamera)) return false;

            _clock.Restart();
            new CollapseClearanceWindowJob
            {
                Ring = _ring,
                Slots = _slots,
                SlotCount = ValidSlots,
                Resolution = _settings.Resolution,
                // Inflated by what the grid cannot see - see ReflexMath.SamplingMargin. Resolved off the
                // head camera alone rather than per slot: a slot's own cell size would be a square
                // root per cell per slot for a number that barely moves across half a second.
                AvatarRadius = frame.AvatarRadius + ReflexMath.SamplingMargin(
                    _headCamera.FullSize, _settings.Resolution,
                    _settings.SamplingMarginRadii * frame.AvatarRadius),
                EdgeWeight = _settings.EdgeWeight,
                InfluenceRadius = _settings.InfluenceRadius,
                Collapsed = _collapsed,
                FirstHit = _firstHit,
            }.Schedule(_collapsed.Length, constants.jobInnerBatchCount).Complete();

            // One wave out of the avatar's own cell, answering "how far, and through what" for every
            // cell at once. Serial by nature and cheap by size: a few thousand relaxations against the
            // couple of milliseconds the rasterizer above already spent.
            var avatarCell = ReflexMath.ClampCell(
                ReflexMath.UvToCell(ReflexMath.WorldToUv(frame.AvatarPosition, _headCamera),
                    _settings.Resolution), _settings.Resolution);

            new RouteClearanceGridJob
            {
                Collapsed = _collapsed,
                FirstHit = _firstHit,
                Resolution = _settings.Resolution,
                CellSize = math.abs(_headCamera.FullSize) /
                           math.max((float2)_settings.Resolution, 1f),
                Origin = avatarCell,
                WalkSpeed = frame.WalkSpeed,
                SecondsPerSlot = _secondsPerSlot,
                RouteCost = _routeCost,
                RouteDistance = _routeDistance,
                RouteFrom = _routeFrom,
                Cost = _routeScratchCost,
                Distance = _routeScratchDistance,
                From = _routeScratchFrom,
                Heap = _routeHeap,
                HeapIndex = _routeHeapIndex,
            }.Run();

            new PickReflexTargetJob
            {
                Collapsed = _collapsed,
                FirstHit = _firstHit,
                RouteCost = _routeCost,
                RouteDistance = _routeDistance,
                RouteFrom = _routeFrom,
                AvatarCell = avatarCell,
                CameraTransform = _headCamera,
                Resolution = _settings.Resolution,
                SlotCount = ValidSlots,
                AvatarPosition = frame.AvatarPosition,
                PreviousTarget = _lastTarget,
                HasPrevious = _hasLastTarget,
                WalkRadius = ReflexMath.WalkRadius(frame.WalkSpeed, _settings.HorizonSeconds),
                ErodeCells = _settings.ErodeCells,
                DashLanding = _settings.DashLanding,
                InDash = frame.InDash,
                Heading = frame.Heading,
                Recovering = _settings.RecoverySeconds > 0f
                             && frame.SinceDamage <= _settings.RecoverySeconds,
                ReachRadius = ReflexMath.AtLeastCells(
                    ReflexMath.WalkRadius(frame.WalkSpeed, _settings.HorizonSeconds),
                    _headCamera.FullSize, _settings.Resolution, _settings.MinReachCells),
                DashRadius = ReflexMath.DashRadius(frame.WalkSpeed, frame.DashSpeed, frame.DashTime,
                    _settings.HorizonSeconds),
                DashTravel = frame.DashSpeed * frame.DashTime,
                CanDash = frame.CanDash,
                IsHorizonFull = IsHorizonFull,
                Comfort = math.max(_settings.ComfortRadii * frame.AvatarRadius,
                    _settings.TargetDeadband),
                WanderDirection = _wander,
                WanderWeight = _settings.WanderWeight,
                WanderSpeed = _settings.WanderSpeed,
                CameraBiasWeight = _settings.CameraBiasWeight,
                CameraSweetSpot = _settings.CameraSweetSpot,
                SwitchMargin = _settings.SwitchMargin,
                HoldRadius = ReflexMath.AtLeastCells(_settings.HoldRadius, _headCamera.FullSize,
                    _settings.Resolution, _settings.MinHoldCells),
                Deadband = _settings.TargetDeadband,
                ArriveRadius = _settings.ArriveRadius,
                DashGainThreshold = _settings.DashGainThreshold,
                HorizonSeconds = _settings.HorizonSeconds,
                DashUrgency = _settings.DashUrgency,
                SecondsPerSlot = _secondsPerSlot,
                DashInvulnerability = frame.DashInvulnerability,
                AlarmRadius = _settings.AlarmRadius,
                Result = _decision,
            }.Run();

            _decideMs = _clock.Elapsed.TotalMilliseconds;

            decision = Deflect(ref state, ref live, frame, _decision.Value);
            if (!decision.Valid) return false;

            // Remembered in WORLD space, so a camera moving under the bot is not itself a reason for
            // it to change its mind - the hysteresis is about the level, not about the view.
            _lastTarget = decision.Target;
            _hasLastTarget = true;
            return true;
        }


        // THE ONE PLACE THE BOT LOOKS AT SOMETHING OTHER THAN ITS OWN GRID, and the reason it lives
        // here rather than inside PickReflexTargetJob is simply that a job cannot schedule another one.
        //
        // The grid decides WHERE to go. This decides only whether the very next step of getting there
        // is physically free, and it decides it against the same geometry the collision pass will use
        // a moment later. Where the two disagree the grid is wrong by construction: its cell is
        // several times wider than the avatar, so it can call a gap safe that is not, or lethal one
        // the avatar would have fitted through. Only the first is worth acting on - the field is
        // deliberately optimistic and the whole bot depends on it staying that way - so this pass may
        // only ever DEFLECT a heading. It never vetoes a destination and never widens the avatar,
        // which is exactly what four measured attempts at sharpening the field all did.
        //
        // A dash with i-frames is exempt: crossing something is what it is for.

        /// <summary> Replaces the decision's heading when the exact geometry says the grid's is not
        /// walkable, taking the smallest deflection that is. </summary>
        private ReflexDecision Deflect(ref LevelState state, ref LevelFrameState live,
            in ReflexFrameContext frame, in ReflexDecision decision)
        {
            var directions = _settings.ProbeDirections;
            if (directions <= 0 || !decision.Valid) return decision;
            if (decision.DashPressed && frame.DashInvulnerability > 0f) return decision;

            var speed = math.length(decision.Direction);
            if (speed <= math.EPSILON) return decision;

            var intended = decision.Direction / speed;
            var steps = _settings.ProbeSteps;
            var reach = math.max(frame.WalkSpeed * _settings.ProbeSeconds, frame.AvatarRadius);

            _probePoints[0] = frame.AvatarPosition;
            for (var d = 0; d < directions; d++)
            {
                var heading = ReflexMath.ProbeDirection(intended, d, directions);
                for (var s = 1; s <= steps; s++)
                    _probePoints[1 + d * steps + (s - 1)] =
                        frame.AvatarPosition + heading * (reach * s / steps);
            }

            _clock.Restart();
            new ProbeExactCollisionJob
            {
                Points = _probePoints,
                Radius = frame.AvatarRadius,
                ShapeSpace = live.FrameIds.ShapeSpace,
                ShapeIndex2Index = live.FrameIds.ShapeIndex2Index,
                CompositeShapes = state.CompositeShapes.CompositeShapes,
                GlobalTransforms = live.FrameInstances.GlobalTransforms,
                ColliderIds = live.FrameShapeInstances.ColliderIds,
                GlobalActiveMasks = live.FrameInstances.GlobalActiveMasks,
                Blocked = _probeBlocked,
            }.Schedule(_settings.ProbeCount, 4).Complete();
            _probeMs = _clock.Elapsed.TotalMilliseconds;

            ProbeInside = _probeBlocked[0];

            // Still committed to a previous deflection, and it is still passable: keep going. Checked
            // against THIS tick's geometry, so a commitment is abandoned the moment it stops working.
            if (_deflectTicks > 0 && math.lengthsq(_deflected) > math.EPSILON)
            {
                _deflectTicks--;
                if (!IsHeadingBlocked(frame, _deflected))
                {
                    ProbeDeflections++;
                    return decision.Deflect(_deflected * speed);
                }

                _deflectTicks = 0;
            }

            // ALREADY INSIDE SOMETHING MEANS THIS PASS HAS NOTHING TO SAY. Every heading out of a cell
            // the avatar is standing in is blocked at its first step, so the fan degenerates into ties
            // and the winner is decided by whichever alignment rounds higher this tick - it flipped
            // direction on almost every frame and took weathergirl from 56% back to 13%. The grid's
            // answer accounts for the route and the future; a local probe of a position that is
            // already lost accounts for neither.
            if (_probeBlocked[0]) return decision;

            // How far each heading survives, nearest point first: one that clears every probed step is
            // free, one that clears none is a wall.
            var bestDirection = -1;
            var bestClear = -1;
            var bestClearance = 0f;
            var bestAlignment = 0f;

            for (var d = 0; d < directions; d++)
            {
                var heading = ReflexMath.ProbeDirection(intended, d, directions);

                var clear = 0;
                while (clear < steps && !_probeBlocked[1 + d * steps + clear]) clear++;

                var furthest = clear == 0
                    ? frame.AvatarPosition
                    : _probePoints[1 + d * steps + (clear - 1)];

                var clearance = SampleCollapsed(furthest);
                var alignment = math.dot(heading, intended);

                if (bestDirection >= 0 && !ReflexMath.IsBetterDeflection(clear, clearance, alignment,
                        bestClear, bestClearance, bestAlignment)) continue;

                bestDirection = d;
                bestClear = clear;
                bestClearance = clearance;
                bestAlignment = alignment;
            }

            // AND IT IS A VETO, NOT AN OPINION. Index 0 is the heading the bot already chose, so it
            // winning changes nothing - and it only LOSES when something along it is actually blocked,
            // because a heading that survives every probed step ties at the top on the first rung and
            // then wins the alignment rung against everything else. Letting "better" rather than
            // "impossible" decide is the over-reach that took weathergirl from 56% to 13%: the grid
            // stopped steering and this started, on evidence covering an eighth of a second.
            //
            // Nothing clear anywhere leaves the decision alone too. A deflection that is equally
            // blocked is not an improvement, it is a different way to be hit, and the grid's answer at
            // least accounts for the future.
            if (bestDirection <= 0 || bestClear <= 0) return decision;

            _deflected = ReflexMath.ProbeDirection(intended, bestDirection, directions);
            _deflectTicks = _settings.ProbeHoldTicks;

            ProbeDeflections++;
            return decision.Deflect(_deflected * speed);
        }

        // ANSWERED OFF THE GRID, NOT OFF THE PROBE, and this doc said the opposite for a while. A held
        // deflection is not in general a fan index: the fan is rooted at the heading the bot chose
        // THIS tick, and the whole reason a deflection is held is that the grid keeps choosing a
        // different one - so the direction being re-checked is usually not one the job tested. The
        // collapsed field is the answer that exists for any heading, and it is the pessimistic one.

        /// <summary> Is anything along this heading, within the probe's reach, occupied? </summary>
        private bool IsHeadingBlocked(in ReflexFrameContext frame, float2 heading)
        {
            var reach = math.max(frame.WalkSpeed * _settings.ProbeSeconds, frame.AvatarRadius);
            var steps = _settings.ProbeSteps;

            for (var s = 1; s <= steps; s++)
            {
                var point = frame.AvatarPosition + heading * (reach * s / steps);
                if (SampleCollapsed(point) <= 0f) return true;
            }

            return false;
        }

        /// <summary> The collapsed field at a world point, or its saturated value off the grid. </summary>
        private float SampleCollapsed(float2 point)
        {
            var uv = ReflexMath.WorldToUv(point, _headCamera);
            if (uv.x < 0f || uv.y < 0f || uv.x > 1f || uv.y > 1f) return _settings.InfluenceRadius;

            var cell = ReflexMath.ClampCell(ReflexMath.UvToCell(uv, _settings.Resolution),
                _settings.Resolution);
            return _collapsed[ReflexMath.CellIndex(cell, _settings.Resolution)];
        }

        public void Dispose()
        {
            _builder?.Dispose();
            _scratch.Dispose();

            if (_work.IsCreated) _work.Dispose();
            if (_ring.IsCreated) _ring.Dispose();
            if (_slots.IsCreated) _slots.Dispose();
            if (_collapsed.IsCreated) _collapsed.Dispose();
            if (_firstHit.IsCreated) _firstHit.Dispose();
            if (_routeCost.IsCreated) _routeCost.Dispose();
            if (_routeDistance.IsCreated) _routeDistance.Dispose();
            if (_routeFrom.IsCreated) _routeFrom.Dispose();
            if (_routeScratchCost.IsCreated) _routeScratchCost.Dispose();
            if (_routeScratchDistance.IsCreated) _routeScratchDistance.Dispose();
            if (_routeScratchFrom.IsCreated) _routeScratchFrom.Dispose();
            if (_routeHeap.IsCreated) _routeHeap.Dispose();
            if (_routeHeapIndex.IsCreated) _routeHeapIndex.Dispose();
            if (_probePoints.IsCreated) _probePoints.Dispose();
            if (_probeBlocked.IsCreated) _probeBlocked.Dispose();
            if (_decision.IsCreated) _decision.Dispose();
        }

        #region Rolling

        /// <summary> Can the cached window answer for this tick, and if so, roll it forward. </summary>
        private bool TryRoll(int stride, in ReflexTickContext tick)
        {
            if (ValidSlots <= 0) return false;
            if (_key.Framerate != tick.Framerate || _key.Seed != tick.Seed) return false;
            if (_key.LevelVersion != tick.LevelVersion) return false;
            if (ReflexMath.StrideChanged(_key.Stride, stride)) return false;

            var advanced = _key.SlotsAdvanced(tick.Frame);
            if (advanced < 0 || advanced > _settings.MaxAdvanceSlotsPerTick) return false;
            if (advanced == 0) return true;

            // The anchor moves by WHOLE slots, not onto the current frame. Snapping it to the playhead
            // would re-phase the sampling grid every roll and quietly demand that the frame land on a
            // boundary - which is the thing that used to destroy the window twice in every three ticks.
            _head = Wrap(_head + advanced);
            _key = new ReflexRingKey(_key.AnchorFrame + advanced * _key.Stride, _key.Stride,
                _key.Framerate, _key.Seed, _key.LevelVersion);
            ValidSlots = math.max(ValidSlots - advanced, 0);
            return true;
        }

        // A discontinuity does NOT rebuild the window here, and that is deliberate rather than lazy.
        // Rebuilding K slots in one tick is K Builds, i.e. a guaranteed hitch on every scrub - and
        // the editor scrubs continuously. The window refills over the following ticks instead, and
        // the bot steers on the horizon it has; a cold ring also refuses to dash, so a short horizon
        // degrades the bot's play without ever making it commit to something it cannot see.

        private void Reanchor(int stride, in ReflexTickContext tick)
        {
            _key = new ReflexRingKey(ReflexMath.SnapAnchor(tick.Frame, stride), stride, tick.Framerate,
                tick.Seed, tick.LevelVersion);
            _head = 0;
            ValidSlots = 0;
        }

        /// <summary> Builds the next few tail slots, within this tick's budget. </summary>
        private int BuildTail(ref LevelState state, in ReflexTickContext tick)
        {
            var target = _key.IsFrozen ? 1 : _settings.RingSlots;
            var built = 0;

            while (ValidSlots < target && built < _settings.MaxBuildsPerTick)
            {
                BuildSlot(ValidSlots, ref state, tick);
                ValidSlots++;
                built++;
            }

            return built;
        }

        private void BuildSlot(int slot, ref LevelState state, in ReflexTickContext tick)
        {
            var frame = _key.AnchorFrame + slot * _key.Stride;

            // Past either end of the level nothing plays, so there is nothing to dodge - filled as
            // clear against the live camera rather than built, which also costs no Build.
            if (frame < FrameRules.MinFrame || frame > FrameRules.LastFrameOf(tick.FrameDuration))
            {
                FillSlotClear(slot, _headCamera);
                return;
            }

            var data = new FrameData(FrameUtils.ToTime(frame, tick.Framerate), frame, false,
                tick.Speed, tick.Time);

            _clock.Restart();
            _builder.BuildGeometry(ref _scratch, ref state, data);
            _buildMs += _clock.Elapsed.TotalMilliseconds;

            // Same discipline LevelPlayer.Simulate uses, with one difference stated on purpose: this
            // reports NOTHING. A lookahead frame dropping objects degrades the bot, not the picture,
            // and a warning per tick on a heavy level would drown the log the player actually reads.
            if (_scratch.FrameIds.HasOverflow && TryGrowScratch())
            {
                _clock.Restart();
                _builder.BuildGeometry(ref _scratch, ref state, data);
                _buildMs += _clock.Elapsed.TotalMilliseconds;
            }

            RasterizeSlot(slot, _scratch.FrameInstances.CameraTransform, ref state, ref _scratch);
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

        #region Slots

        private int Wrap(int index)
        {
            var slots = _settings.RingSlots;
            index %= slots;
            return index < 0 ? index + slots : index;
        }

        private int SlotBase(int slot) => Wrap(_head + slot) * _settings.CellCount;

        private void RasterizeSlot(int slot, in RectTransform2D camera, ref LevelState state,
            ref LevelFrameState source)
        {
            var slotBase = SlotBase(slot);
            ClearSlot(slotBase);
            _slotCameras[Wrap(_head + slot)] = camera;

            if (!ReflexMath.IsUsableCamera(camera)) return;

            _clock.Restart();
            new RasterizeClearanceGridJob
                {
                    ShapeSpace = source.FrameIds.ShapeSpace,
                    ShapeIndex2Index = source.FrameIds.ShapeIndex2Index,
                    ColliderIds = source.FrameShapeInstances.ColliderIds,
                    GlobalActiveMasks = source.FrameInstances.GlobalActiveMasks,
                    GlobalTransforms = source.FrameInstances.GlobalTransforms,
                    CompositeShapes = state.CompositeShapes.CompositeShapes,
                    CameraTransform = camera,
                    Resolution = _settings.Resolution,
                    SlotBase = slotBase,
                    InfluenceRadius = _settings.InfluenceRadius,
                    UseTriangleDistance = _settings.UseTriangleDistance,
                    Cells = _ring,
                    Work = _work,
                    SkipSettledCells = _settings.SkipSettledCells,
                }.Schedule(source.FrameIds.ShapeSpace.ScheduleCount, constants.jobInnerBatchCount)
                .Complete();

            RasterScheduled += source.FrameIds.ShapeSpace.ScheduleCount;
            _rasterizeMs += _clock.Elapsed.TotalMilliseconds;
        }

        /// <summary> Zeroes the tally, and allocates it on the first tick that needs it - the same
        /// lazy-once discipline every other buffer here follows. </summary>
        private void ResetWork()
        {
            if (!_work.IsCreated)
                _work = new NativeArray<long>(4, Allocator.Persistent);

            for (var i = 0; i < _work.Length; i++) _work[i] = 0L;
            RasterScheduled = 0L;
        }

        private void FillSlotClear(int slot, in RectTransform2D camera)
        {
            ClearSlot(SlotBase(slot));
            _slotCameras[Wrap(_head + slot)] = camera;
        }

        private void ClearSlot(int slotBase)
        {
            var clear = ReflexMath.EncodeClearance(_settings.InfluenceRadius,
                _settings.InfluenceRadius);
            var end = slotBase + _settings.CellCount;
            for (var i = slotBase; i < end; i++) _ring[i] = clear;
        }

        // REBUILT WHOLE, EVERY TICK, AND NOT ONE ENTRY OF IT MAY BE CARRIED OVER. All three fields of
        // a ReflexSlotMap are answers about a slot's relationship to THIS tick, and a roll or a
        // camera move invalidates every one of them:
        //
        //   Base is the slot's physical cell range, and rolling changes which physical slot a logical
        //   one names - Wrap(_head + slot) moves under every entry when _head does.
        //   M/T map the LIVE head camera's uv into the slot's own, so they go stale the moment the
        //   head camera moves, which on a panning level is every frame.
        //   Slack is how far ahead the slot now sits, and a slot the ring rolled onto is nearer than
        //   it was.
        //
        // Written per slot as the slot was BUILT, none of that held: only the head and the tail are
        // rewritten in a full ring - the tail is the only slot BuildTail ever reaches once ValidSlots
        // has caught up with RingSlots - so every interior entry kept the base, the map and the slack
        // it was given during the cold fill. The window then read the same two grids over and over
        // through transforms belonging to an earlier second, rotating one place per roll, and only
        // came back into phase once every RingSlots rolls. The head slot is rasterized from the live
        // frame, so what was on screen stayed right and only the FUTURE was scrambled - which is
        // exactly the shape of a bot that dodges what it can see and walks into what it cannot.
        // GamePlayer.Tests' ReflexRingRollTests is what fails if a slot goes back to keeping any of
        // this. Cost is RingSlots affine compositions a tick, against a rasterizer that walks
        // thousands of cells.

        /// <summary> Re-resolves every live slot against the current head, camera and phase. </summary>
        private void RefreshSlotMaps()
        {
            for (var slot = 0; slot < ValidSlots; slot++)
            {
                var physical = Wrap(_head + slot);
                var camera = _slotCameras[physical];

                var ahead = slot * _secondsPerSlot;
                var slack = ReflexMath.SlotSlack(ahead, _settings.DecaySeconds,
                    _settings.InfluenceRadius);

                if (!ReflexMath.ComposeSlotMap(_headCamera, camera, out var m, out var t))
                {
                    m = float2x2.identity;
                    t = float2.zero;
                }

                _slots[slot] = new ReflexSlotMap(physical * _settings.CellCount, m, t,
                    camera.FullSize, slack);
            }
        }

        #endregion
    }
}