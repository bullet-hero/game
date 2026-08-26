using Unity.Mathematics;

namespace BH.GamePlayer.Models.Bot
{
    // Everything the bot is tuned by, flattened into one blittable value a job can carry. It is a
    // SNAPSHOT of the authoring asset rather than a reference to it: a job cannot hold a
    // ScriptableObject, and re-reading a managed field per cell would defeat the point of the grid.

    /// <summary>
    /// The bot's tunables in the form its jobs consume - see <see cref="BotSettings"/> for what each
    /// one means and where it is authored.
    /// </summary>
    public readonly struct BotRuntimeSettings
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

        /// <summary> How far from the previous target the hysteresis bonus still reaches. </summary>
        public readonly float HoldRadius;

        /// <summary> Inside this distance the bot tapers off instead of running at full speed. </summary>
        public readonly float ArriveRadius;

        /// <summary> How long the emitted movement vector takes to turn. This is the velocity DELTA:
        /// the field can change instantly, the bot's answer to it may not. </summary>
        public readonly float SteeringResponse;

        /// <summary> How much of the time left the bot spends walking before it decides to dash. </summary>
        public readonly float DashUrgency;

        /// <summary> Log one line per this many seconds while the bot is running. 0 is silent. </summary>
        public readonly float DiagnosticsInterval;

        public BotRuntimeSettings(float horizonSeconds, int ringSlots, int2 resolution,
            float influenceRadius, float decaySeconds, float edgeWeight, float switchMargin,
            float targetDeadband, float dashGainThreshold, int maxBuildsPerTick,
            int maxAdvanceSlotsPerTick, bool useTriangleDistance, float comfortRadii,
            float wanderWeight, float wanderPeriod, float wanderSpeed, float cameraBiasWeight,
            float cameraSweetSpot, float samplingMarginRadii,
            float holdRadius,
            float arriveRadius, float steeringResponse, float dashUrgency,
            float diagnosticsInterval)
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
            HoldRadius = holdRadius;
            ArriveRadius = arriveRadius;
            SteeringResponse = steeringResponse;
            DashUrgency = dashUrgency;
            DiagnosticsInterval = diagnosticsInterval;
        }

        /// <summary> Cells in one slot's grid. </summary>
        public int CellCount => Resolution.x * Resolution.y;

        /// <summary> Cells across the whole ring. </summary>
        public int RingCellCount => CellCount * RingSlots;
    }
}
