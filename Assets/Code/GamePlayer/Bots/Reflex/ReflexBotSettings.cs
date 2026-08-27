using BH.GamePlayer.Bots.Reflex.Jobs;
using BH.GamePlayer.Bots.Reflex.Models;
using Unity.Mathematics;
using UnityEngine;

namespace BH.GamePlayer.Bots.Reflex
{
    // THE REFLEX BOT's tuning, in an asset of its own rather than as a block on LevelPlayerSettings,
    // and the reason is the one constraint this whole feature was designed against: it has to be
    // removable in one pass. Nothing in the simulation core references this type, and deleting the
    // Bots/Reflex folder plus ReflexBotDriver leaves LevelPlayer byte-identical to what it was.
    //
    // Numbers here are what this bot is LIKE. Which grid it is thinking about right now is not a
    // setting and lives in ReflexLookahead; WHICH bot plays, if any, is the host's question
    // (LevelPlayerInfo.Bot in game, UserSettings.GameEditor.Player.Bot in the editor).

    /// <summary>
    /// How the reflex bot looks ahead and how it chooses where to stand.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Player/" + nameof(ReflexBotSettings), fileName = nameof(ReflexBotSettings))]
    public class ReflexBotSettings : ScriptableObject
    {
        /// <summary> Smallest grid worth resolving: below this a cell is wider than the avatar and the
        /// argmax stops meaning anything. </summary>
        public const int MinResolution = 8;

        public const int MaxResolution = 256;
        public const int MaxRingSlots = 240;

        // The horizon is in REAL seconds rather than in level frames, because that is the unit the
        // avatar reacts in: PlayerService advances the inframe clock by raw deltaTime, unscaled by
        // speedModifier, so an avatar does not slow down when the level does.
        //
        // RingSlots and HorizonSeconds together decide the COST. Slots consumed per tick is
        // RingSlots / (HorizonSeconds * displayFps) at every playback speed - so 30 slots over half a
        // second is exactly one new frame built per tick at 60fps, whatever the level is doing.

        // RingSlots is the COST DIAL, and it is not what it looks like. The horizon is fixed in real
        // seconds, so halving the slot count doubles the stride and keeps the same reach - what
        // actually changes is how often a future frame has to be BUILT, which is the one expensive
        // thing here (a full LevelFrameStateBuilder.Build, with Burst off). 30 slots over 0.5s at 60fps
        // is one Build every tick; 10 is one every third tick for the same half second, sampled every
        // three frames instead of every one. On a busy level that difference is the whole feature
        // being affordable.

        [Header("Horizon")]
        [SerializeField, Min(0f)] private float _horizonSeconds = 0.5f;
        [SerializeField, Range(1, MaxRingSlots)] private int _ringSlots = 10;

        /// <summary> How much of the horizon the editor's preview keeps. The editor scrubs constantly,
        /// so most of its ring is rebuild that never gets used. </summary>
        [SerializeField, Range(0.1f, 1f)] private float _editorHorizonScale = 0.5f;

        // The grid is the OTHER cost dial, and it bounds the rasterizer quadratically. It is also the
        // only bound the rasterizer has: a per-shape footprint cap used to sit on top of it and was a
        // correctness bug - it trimmed a screen-filling collider to its middle and left the rest
        // reading as clear, so the bot sat inside lethal objects. Shrink this instead.

        [Header("Grid")]
        [SerializeField] private Vector2Int _resolution = new(32, 18);

        /// <summary> Past this distance a collider is not a consideration at all. It also bounds how
        /// many cells one shape has to touch, which is what makes the rasterizer cheap. </summary>
        [SerializeField, Min(0f)] private float _influenceRadius = 4f;

        /// <summary> Refine the box distance through the collider's real triangles. Off by default -
        /// the box is a proven lower bound, so it errs towards caution, which is the right direction
        /// for a dodger. </summary>
        [SerializeField] private bool _useTriangleDistance;


        [Header("Weighting")]
        [SerializeField, Min(0f)] private float _decaySeconds = 0.25f;

        /// <summary> How much the camera's own edge counts as an obstacle: 1 treats the frame border
        /// exactly like a bullet, 0 ignores it. This is the whole of "equidistant from the colliders
        /// AND from the ends of the camera" - the edge is a soft constraint (it costs mobility) where
        /// a bullet is a hard one (it costs a life), so it does not default to 1. </summary>
        [SerializeField, Range(0f, 1f)] private float _edgeWeight = 0.6f;

        [Header("Steering")]
        /// <summary> How much better a challenger has to be before the bot abandons the target it
        /// already chose. Two near-equal cells otherwise trade the target every single frame. </summary>
        [SerializeField, Min(0f)] private float _switchMargin = 0.1f;

        /// <summary> Closer than this to its target, the bot asks for nothing at all. </summary>
        [SerializeField, Min(0f)] private float _targetDeadband = 0.05f;

        /// <summary> How much more clearance a dash has to buy before it is worth spending it to
        /// reach somewhere otherwise unreachable. </summary>
        [SerializeField, Min(0f)] private float _dashGainThreshold = 0.5f;

        /// <summary> How much of the time left the bot will spend walking before it decides walking
        /// will not get it there in time and dashes instead. Below 1 so it commits with a margin.
        /// This is the reason a good player spends a dash most often, and the bot ignored it. </summary>
        [SerializeField, Range(0.1f, 1f)] private float _dashUrgency = 0.75f;

        // TOLERANCE, and it is the difference between a bot that plays and a bot that fidgets. Without
        // it the goal is "as much room as possible", saturating only at the influence radius - so a
        // pocket the avatar fits in perfectly well still reads as bad, somewhere across the screen
        // reads as good, and the bot spends the whole level trying to migrate. Where the migration is
        // blocked it oscillates on the boundary instead, which is what "jumps back and forth, cannot
        // get past two thin lasers" is. Measured in the avatar's OWN radii, because how much room is
        // enough is a question about the thing that has to fit.

        /// <summary> How much clearance counts as "enough", in avatar radii. Past it a cell is not a
        /// better place to stand, only a different one - so the bot stays where it already is. </summary>
        [SerializeField, Min(0f)] private float _comfortRadii = 2f;

        // A bot with tolerance settles, and a settled bot stands perfectly still - which reads as
        // broken rather than as safe. The drift gives it somewhere to be going when nothing is making
        // it go anywhere, and it only ever decides between cells the comparison has already called
        // equally comfortable.

        /// <summary> How strongly the drift breaks ties between comfortable cells. Small on purpose:
        /// it decides between equals and must never outweigh real clearance. </summary>
        [SerializeField, Min(0f)] private float _wanderWeight = 0.05f;

        /// <summary> Seconds the drift takes to turn to a new heading. </summary>
        [SerializeField, Min(0.1f)] private float _wanderPeriod = 2.5f;

        /// <summary> Fraction of full speed the bot strolls at while it is only wandering. Without
        /// this the drift turns every safe stretch into a full-speed sprint across the screen. </summary>
        [SerializeField, Range(0f, 1f)] private float _wanderSpeed = 0.35f;

        // Neither hugging the border nor parked dead centre. The border is already a real constraint
        // (ReflexMath.EdgeClearance); this is only about where the bot chooses to idle once nothing is
        // pushing it, and the centre is the half that has to be asked for - capping the edge term made
        // the middle of the frame neutral rather than unattractive, and neutral still wins every tie.

        /// <summary> How strongly where-in-the-frame a cell sits breaks ties between comfortable cells.
        /// Same tier as the drift, so it can never outweigh real clearance. 0 disables it. </summary>
        [SerializeField, Min(0f)] private float _cameraBiasWeight = 0.08f;

        /// <summary> Where in the frame the bot would rather idle: 0 is the camera's centre, 1 its
        /// border. Halfway by default - the preference falls to nothing at both ends. </summary>
        [SerializeField, Range(0f, 1f)] private float _cameraSweetSpot = 0.5f;

        // The field samples cell CENTRES, so its value is only good to half a cell's diagonal - and
        // this is the ceiling on how much of that the bot is told to allow for, measured in its own
        // radii. Zero, because at the shipped grid a cell is eight avatars across and any allowance at
        // all removes gaps the bot depends on: measured at 46% of weathergirl cleared with it off and
        // 13% with it on, whether applied whole or capped at one radius. See ReflexMath.SamplingMargin.

        /// <summary> Ceiling on the sampling margin, in avatar radii. 0 disables it. </summary>
        [SerializeField, Min(0f)] private float _samplingMarginRadii;

        // THE EXACT CHECK, over a handful of points, laid over the grid rather than replacing it. The
        // grid answers about regions and cannot answer "is this circle touching that triangle" - on a
        // wide camera one of its cells is fourteen avatar radii across. This is the same
        // broadphase/narrowphase split the collision system itself uses.
        //
        // The point count is a real tunable rather than a budget, because all of them go through ONE
        // job (ProbeExactCollisionJob) instead of one dispatch each. Doubling the fan costs another
        // pass of a loop that is already running.

        /// <summary> Headings the narrowphase tests, the bot's own included. 0 disables the pass. </summary>
        [SerializeField, Range(0, 64)] private int _probeDirections = 16;

        /// <summary> Points along each heading - more of them catch a collider the bot would clip on
        /// the way rather than at the end. </summary>
        [SerializeField, Range(1, 8)] private int _probeSteps = 3;

        /// <summary> How far ahead the furthest probe point sits, in seconds of walking. </summary>
        [SerializeField, Min(0f)] private float _probeSeconds = 0.12f;

        /// <summary> Ticks a deflection is held before the grid steers again. Without a hold the
        /// override alternates every tick against a grid that keeps pointing the same way. </summary>
        [SerializeField, Range(0, 30)] private int _probeHoldTicks = 8;

        /// <summary> How far around the avatar the "something is coming" alarm looks, in cells. Zero
        /// asks only the cell it stands in, which on a wide camera is a sample up to four world units
        /// away - ten times the avatar's radius. </summary>
        [SerializeField, Range(0, 3)] private int _alarmRadius = 1;

        /// <summary> Smallest reach the candidate filter may have, in CELLS. Below about one the
        /// filter degenerates into "you may not leave the cell you are in" whenever the camera is wide
        /// enough that a cell outgrows what the avatar walks in a horizon. </summary>
        [SerializeField, Range(0f, 4f)] private float _minReachCells = 2f;

        /// <summary> Cells of safe ground a candidate must have AROUND it before it counts as fully
        /// comfortable. Zero scores each cell alone, which prefers the nearest safe cell - and the
        /// nearest safe cell is the one against the danger. </summary>
        [SerializeField, Range(0, 2)] private int _erodeCells = 1;

        // AFTER A HIT THE DASH IS CHEAP, AND THAT IS A FACT ABOUT THE GAME RATHER THAN A PREFERENCE.
        // GameSettings.DamageTimeout means a second collision inside this window costs no life at all,
        // so crossing a hazard to get clear of it is free - which is exactly what the bot could not
        // otherwise afford. The knockback has also just put it somewhere it did not choose, so what it
        // most needs is to LEAVE, and walking out is what it was already too slow to do.
        //
        // Match this to GameSettings.DamageTimeout; longer only spends dashes for nothing.

        /// <summary> Seconds after a hit during which the bot spends the dash freely to get clear.
        /// Zero switches the behaviour off. </summary>
        [SerializeField, Min(0f)] private float _recoverySeconds = 1f;

        /// <summary> How far from the target it was already heading the bot still prefers to keep
        /// going. A hold that covers only one cell flickers at that cell's own boundary. </summary>
        [SerializeField, Min(0f)] private float _holdRadius = 1.5f;

        /// <summary> Floor under that radius, in CELLS. The candidates competing with the incumbent
        /// are its NEIGHBOURING CELLS, so a hold that does not reach one of them holds nothing. </summary>
        [SerializeField, Range(0, 3)] private int _minHoldCells = 1;

        /// <summary> Inside this distance the bot slows down instead of running at full speed into
        /// its target and bouncing back off it. </summary>
        [SerializeField, Min(0f)] private float _arriveRadius = 1.2f;

        /// <summary> How long the emitted movement vector takes to turn - the velocity DELTA. The
        /// clearance field can change between one frame and the next; the bot's answer to it may not,
        /// or the result reads as a twitch rather than as a decision. </summary>
        [SerializeField, Min(0f)] private float _steeringResponse = 0.045f;

        // NOT ZERO, AND NOT THE WALKING NUMBER EITHER - see BotService for the whole argument. Turning
        // instantly mid-dash makes the bot jitter; turning at the walking rate spends about nine world
        // units mid-turn at dash speed, which is the unresponsiveness that was watched.

        /// <summary> The same, for the frames of a dash. </summary>
        [SerializeField, Min(0f)] private float _dashSteeringResponse = 0.02f;

        [Header("Budget")]
        /// <summary> Future frames built per tick while the ring refills after a discontinuity. Small
        /// on purpose: the point of a lazy rebuild is that a scrub costs no frame time. </summary>
        [SerializeField, Range(1, 16)] private int _maxBuildsPerTick = 2;

        /// <summary> Past this many slots consumed in one tick the playhead is treated as discontinuous
        /// rather than merely fast. </summary>
        [SerializeField, Range(1, 32)] private int _maxAdvanceSlotsPerTick = 4;

        /// <summary> Whether a dash is refused when the point a dash-length along its bearing is
        /// worse than standing where it is. See PickReflexTargetJob for what that estimate is worth now
        /// that a dash steers rather than committing to a straight line. </summary>
        [SerializeField] private bool _dashLanding = true;

        /// <summary> Whether the rasterizer skips a cell no shape can improve. Purely a cost setting -
        /// see RasterizeClearanceGridJob; off restores the behaviour it replaced. </summary>
        [SerializeField] private bool _skipSettledCells = true;

        [Header("Diagnostics")]
        /// <summary> Seconds between diagnostic log lines while the bot runs. 0 is silent. </summary>
        [SerializeField, Min(0f)] private float _diagnosticsInterval;

        public float HorizonSeconds => _horizonSeconds;
        public float InfluenceRadius => _influenceRadius;
        public int MaxBuildsPerTick => _maxBuildsPerTick;

        /// <summary> The tunables in the blittable form a job carries. </summary>
        /// <param name="editorPreview"> Whether this is the editor's preview player, which keeps only
        /// part of the horizon. </param>
        public ReflexRuntimeSettings ToRuntime(bool editorPreview = false)
        {
            var slots = _ringSlots;
            if (editorPreview) slots = math.max((int)math.round(slots * _editorHorizonScale), 1);

            var resolution = math.clamp(new int2(_resolution.x, _resolution.y),
                MinResolution, MaxResolution);

            return new ReflexRuntimeSettings(
                math.max(_horizonSeconds, 0f),
                math.clamp(slots, 1, MaxRingSlots),
                resolution,
                math.max(_influenceRadius, 0f),
                math.max(_decaySeconds, 0f),
                math.saturate(_edgeWeight),
                math.max(_switchMargin, 0f),
                math.max(_targetDeadband, 0f),
                math.max(_dashGainThreshold, 0f),
                math.max(_maxBuildsPerTick, 1),
                math.max(_maxAdvanceSlotsPerTick, 1),
                _useTriangleDistance,
                math.max(_comfortRadii, 0f),
                math.max(_wanderWeight, 0f),
                math.max(_wanderPeriod, 0.1f),
                math.saturate(_wanderSpeed),
                math.max(_cameraBiasWeight, 0f),
                math.saturate(_cameraSweetSpot),
                math.max(_samplingMarginRadii, 0f),
                math.clamp(_probeDirections, 0, 64),
                math.clamp(_probeSteps, 1, 8),
                math.max(_probeSeconds, 0f),
                math.clamp(_probeHoldTicks, 0, 30),
                math.clamp(_alarmRadius, 0, 3),
                math.clamp(_minReachCells, 0f, 4f),
                math.clamp(_minHoldCells, 0f, 3f),
                math.clamp(_erodeCells, 0, 2),
                math.max(_recoverySeconds, 0f),
                math.max(_holdRadius, 0f),
                math.max(_arriveRadius, 0f),
                math.max(_steeringResponse, 0f),
                math.max(_dashSteeringResponse, 0f),
                math.clamp(_dashUrgency, 0.1f, 1f),
                math.max(_diagnosticsInterval, 0f),
                _dashLanding, _skipSettledCells);
        }
    }
}

// Tuning lives in Assets/Settings/Game/ReflexBotSettings.asset; Docs/Bots/REFLEX_BOT.md records
// what every one of these numbers was measured at and against which corpus level.
