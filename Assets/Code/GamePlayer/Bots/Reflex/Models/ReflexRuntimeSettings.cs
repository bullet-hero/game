using BH.GamePlayer.Bots.Reflex;
using Unity.Mathematics;

namespace BH.GamePlayer.Bots.Reflex.Models
{
    // Everything the bot is tuned by, flattened into one blittable value a job can carry. It is a
    // SNAPSHOT of the authoring asset rather than a reference to it: a job cannot hold a
    // ScriptableObject, and re-reading a managed field per cell would defeat the point of the grid.

    /// <summary>
    /// The bot's tunables in the form its jobs consume - see <see cref="ReflexBotSettings"/> for what each
    /// one means and where it is authored.
    /// </summary>
    public readonly struct ReflexRuntimeSettings
    {
        /// <summary> How far ahead the bot looks, in REAL seconds - not level frames. The avatar
        /// reacts in real time (PlayerService advances the inframe clock by raw deltaTime, unscaled
        /// by speedModifier), so its horizon has to be measured in the same unit. </summary>
        public readonly float HorizonSeconds;

        /// <summary> How many frames of the future the ring holds. Choosing this equal to
        /// HorizonSeconds * targetFps is what makes the ring consume exactly one slot - i.e. build
        /// exactly one frame - per tick at EVERY playback speed. </summary>
        public readonly int RingSlots;

        /// <summary> Grid size of one slot, in cells. </summary>
        public readonly int2 Resolution;

        /// <summary> Clearance is saturated here: past this distance a collider is simply not a
        /// consideration, which is what bounds how many cells one shape has to touch. </summary>
        public readonly float InfluenceRadius;

        /// <summary> Time constant of the window's decay. A slot this far ahead counts for 1/e of a
        /// slot happening now. </summary>
        public readonly float DecaySeconds;

        /// <summary> How much the camera's own edge counts as an obstacle. 1 treats the frame border
        /// exactly like a bullet, 0 ignores it - this is the whole of "equidistant from the colliders
        /// AND from the ends of the camera". </summary>
        public readonly float EdgeWeight;

        /// <summary> How much better a challenger cell must be before the bot abandons the target it
        /// already chose. Without it two near-equal cells trade the target every frame. </summary>
        public readonly float SwitchMargin;

        /// <summary> Closer than this to its target, the bot emits no direction at all. Same class of
        /// fix as AvatarController.ArrivedDistance: the twitch is never the position, it is the squish
        /// spring, the eye tween and the move trail restarting on every frame that claims movement.
        /// </summary>
        public readonly float TargetDeadband;

        /// <summary> How much more clearance a dash has to buy before it is worth spending. </summary>
        public readonly float DashGainThreshold;

        /// <summary> How many future frames may be built in one tick while the ring refills. The whole
        /// point of a lazy rebuild is that a scrub costs no frame time, so this is small. </summary>
        public readonly int MaxBuildsPerTick;

        /// <summary> Past this many slots consumed in one tick the playhead is treated as
        /// discontinuous rather than merely fast. </summary>
        public readonly int MaxAdvanceSlotsPerTick;

        /// <summary> Refine the box distance through the collider's real triangles. Off by default:
        /// the box is a proven LOWER bound, so it is pessimistic, which is the correct direction for
        /// a dodger and far cheaper. </summary>
        public readonly bool UseTriangleDistance;

        /// <summary> How much clearance, in AVATAR RADII, counts as "enough" - past it a cell is not
        /// a better place to stand, merely a different one. </summary>
        public readonly float ComfortRadii;

        /// <summary> How strongly the drift breaks ties between comfortable cells. </summary>
        public readonly float WanderWeight;

        /// <summary> Seconds the drift takes to turn to a new heading. </summary>
        public readonly float WanderPeriod;

        /// <summary> Fraction of full speed the bot strolls at while it is only wandering. </summary>
        public readonly float WanderSpeed;

        /// <summary> How strongly where-in-the-frame a cell sits breaks ties between comfortable
        /// cells. </summary>
        public readonly float CameraBiasWeight;

        /// <summary> Where in the frame the bot would rather idle: 0 is the camera's centre, 1 its
        /// border, and the preference falls away towards both. </summary>
        public readonly float CameraSweetSpot;

        /// <summary> Ceiling on the sampling margin, in AVATAR RADII. 0 disables it. </summary>
        public readonly float SamplingMarginRadii;

        /// <summary> Headings the exact narrowphase tests, including the one the bot already chose.
        /// 0 disables the whole pass. </summary>
        public readonly int ProbeDirections;

        /// <summary> Points tested along each heading. </summary>
        public readonly int ProbeSteps;

        /// <summary> How far ahead, in seconds of walking, the furthest probe point sits. </summary>
        public readonly float ProbeSeconds;

        /// <summary> Ticks a deflection is held for before the grid steers again. </summary>
        public readonly int ProbeHoldTicks;

        /// <summary> How far around the avatar the "something is coming" alarm looks, in CELLS. Zero
        /// asks only the cell the avatar stands in. </summary>
        public readonly int AlarmRadius;

        // THE FLOOR UNDER THE REACH FILTER, IN CELLS, AND IT IS THERE BECAUSE THE FILTER IS COMPARED
        // AGAINST CELL CENTRES. What the filter means is "do not chase what you cannot get to before
        // the danger does"; what it says is "your target must be within moveSpeed * horizon". Those
        // agree only while a cell is smaller than that distance. On volcano they do not: the reach is
        // five world units and a cell on that level's widest camera is 5.57, so every neighbouring
        // cell centre is out of reach by construction and the bot may choose only the cell it is
        // already standing in - which is not a fact about the avatar, it is an artefact of the grid.
        //
        // Raising the floor does NOT make the bot think it is faster: WalkRadius keeps its physical
        // meaning everywhere it means one (the seconds-to-impact estimate, the length of a route step,
        // the escape vector). This number widens only the set of cells allowed to compete.

        /// <summary> Smallest reach the candidate filter may have, in CELLS of the grid. </summary>
        public readonly float MinReachCells;

        /// <summary> Smallest radius the target hysteresis may have, in CELLS. A hold narrower than a
        /// cell can never reach the neighbour it is competing with, so it holds nothing at all. </summary>
        public readonly float MinHoldCells;

        /// <summary> How many cells around a candidate are folded into its score. </summary>
        public readonly int ErodeCells;

        /// <summary> Seconds after a hit during which the dash is spent freely to get clear. </summary>
        public readonly float RecoverySeconds;

        /// <summary> How far from the previous target the hysteresis bonus still reaches. </summary>
        public readonly float HoldRadius;

        /// <summary> Inside this distance the bot tapers off instead of running at full speed. </summary>
        public readonly float ArriveRadius;

        /// <summary> How long the emitted movement vector takes to turn. This is the velocity DELTA:
        /// the field can change instantly, the bot's answer to it may not. </summary>
        public readonly float SteeringResponse;

        /// <summary> The same, for the frames of a dash. </summary>
        public readonly float DashSteeringResponse;

        /// <summary> How much of the time left the bot spends walking before it decides to dash. </summary>
        public readonly float DashUrgency;

        /// <summary> Log one line per this many seconds while the bot is running. 0 is silent. </summary>
        public readonly float DiagnosticsInterval;

        /// <summary> Whether a dash is refused over where it would land. </summary>
        public readonly bool DashLanding;

        /// <summary> Whether the rasterizer skips a cell no shape can improve. </summary>
        public readonly bool SkipSettledCells;

        public ReflexRuntimeSettings(float horizonSeconds, int ringSlots, int2 resolution,
            float influenceRadius, float decaySeconds, float edgeWeight, float switchMargin,
            float targetDeadband, float dashGainThreshold, int maxBuildsPerTick,
            int maxAdvanceSlotsPerTick, bool useTriangleDistance, float comfortRadii,
            float wanderWeight, float wanderPeriod, float wanderSpeed, float cameraBiasWeight,
            float cameraSweetSpot, float samplingMarginRadii,
            int probeDirections, int probeSteps, float probeSeconds, int probeHoldTicks,
            int alarmRadius,
            float minReachCells,
            float minHoldCells,
            int erodeCells,
            float recoverySeconds,
            float holdRadius,
            float arriveRadius, float steeringResponse, float dashSteeringResponse,
            float dashUrgency,
            float diagnosticsInterval, bool dashLanding = true,
            bool skipSettledCells = true)
        {
            HorizonSeconds = horizonSeconds;
            RingSlots = ringSlots;
            Resolution = resolution;
            InfluenceRadius = influenceRadius;
            DecaySeconds = decaySeconds;
            EdgeWeight = edgeWeight;
            SwitchMargin = switchMargin;
            TargetDeadband = targetDeadband;
            DashGainThreshold = dashGainThreshold;
            MaxBuildsPerTick = maxBuildsPerTick;
            MaxAdvanceSlotsPerTick = maxAdvanceSlotsPerTick;
            UseTriangleDistance = useTriangleDistance;
            ComfortRadii = comfortRadii;
            WanderWeight = wanderWeight;
            WanderPeriod = wanderPeriod;
            WanderSpeed = wanderSpeed;
            CameraBiasWeight = cameraBiasWeight;
            CameraSweetSpot = cameraSweetSpot;
            SamplingMarginRadii = samplingMarginRadii;
            ProbeDirections = probeDirections;
            ProbeSteps = probeSteps;
            ProbeSeconds = probeSeconds;
            ProbeHoldTicks = probeHoldTicks;
            AlarmRadius = alarmRadius;
            MinReachCells = minReachCells;
            MinHoldCells = minHoldCells;
            ErodeCells = erodeCells;
            RecoverySeconds = recoverySeconds;
            HoldRadius = holdRadius;
            ArriveRadius = arriveRadius;
            SteeringResponse = steeringResponse;
            DashSteeringResponse = dashSteeringResponse;
            DashUrgency = dashUrgency;
            DiagnosticsInterval = diagnosticsInterval;
            DashLanding = dashLanding;
            SkipSettledCells = skipSettledCells;
        }

        /// <summary> Points the narrowphase tests per tick: the avatar itself, then a fan. </summary>
        public int ProbeCount => ProbeDirections <= 0 ? 0 : 1 + ProbeDirections * ProbeSteps;

        /// <summary> Cells in one slot's grid. </summary>
        public int CellCount => Resolution.x * Resolution.y;

        /// <summary> Cells across the whole ring. </summary>
        public int RingCellCount => CellCount * RingSlots;
    }
}
