using BH.GamePlayer.Bots.Warm.Models;
using Unity.Mathematics;
using UnityEngine;

namespace BH.GamePlayer.Bots.Warm
{
    // WHAT THE WARM BOT IS TUNED BY. Read Docs/Bots/WARM_BOT.md before moving any of these - most of
    // them trade the same two things against each other, and which way is not obvious from the field
    // name alone:
    //
    //   FINER PLAN  <->  LONGER BAKE. Resolution and PreferredStride both multiply the sweep, which
    //   is where nearly all the time goes; MaxMemoryMb then raises the stride behind the author's
    //   back on a long level, so a number that fits a two-minute level is not a number that fits a
    //   six-minute one.
    //
    //   STRONGER PROMISE  <->  LONGER BAKE. VerifyStride is what backs "zero damage": it replays the
    //   route against the real narrowphase, and at 1 it builds every frame of the level a second
    //   time. Raising it does not make the bot worse at dodging - it makes the bake worse at KNOWING
    //   whether it dodged.
    //
    // The grid tunables mean exactly what their reflex twins mean and were taken from that bot's
    // measured configuration rather than re-derived. Two of them carry a dependency nothing enforces:
    // ComfortRadii is set so comfort lands on the field's saturation point, and SamplingMarginRadii
    // so it resolves to about half a cell diagonal - move Resolution or InfluenceRadius and both have
    // to move with them.

    /// <summary> Tunables for the warm bot's route bake. </summary>
    [CreateAssetMenu(menuName = "Game/Player/" + nameof(WarmBotSettings), fileName = nameof(WarmBotSettings))]
    public class WarmBotSettings : ScriptableObject
    {
        public const int MinResolution = 8;
        public const int MaxResolution = 256;
        public const int MaxStride = 32;

        [Header("Grid")]

        /// <summary> Grid size of one planning slot. Bounds the rasterizer quadratically and the
        /// bake's memory linearly - the two costs this whole design is squeezed between. </summary>
        [SerializeField] private Vector2Int _resolution = new(64, 36);

        /// <summary> Frames between two planning slots. 1 plans every frame; the memory cap may raise
        /// this on a long level whatever is written here. </summary>
        [SerializeField, Range(1, MaxStride)] private int _preferredStride = 2;

        /// <summary> Clearance saturates here. Past this a collider is not a consideration. </summary>
        [SerializeField, Min(0f)] private float _influenceRadius = 4f;

        /// <summary> Solve against real triangles rather than the shape's OBB. About four times the
        /// rasterization; the OBB is a proven lower bound and errs towards caution. </summary>
        [SerializeField] private bool _useTriangleDistance;

        /// <summary> How much the camera's own edge counts as an obstacle. Not 1: leaving the frame
        /// costs mobility, a bullet costs a life. </summary>
        [SerializeField, Range(0f, 1f)] private float _edgeWeight = 0.6f;

        /// <summary> Inflates the avatar when a cell centre is read, in avatar radii, capped at half a
        /// cell diagonal. </summary>
        [SerializeField, Min(0f)] private float _samplingMarginRadii = 12f;

        /// <summary> Clearance that counts as comfortable, in avatar radii. </summary>
        [SerializeField, Min(0f)] private float _comfortRadii = 9f;

        [Header("Plan")]

        /// <summary> What one lethal cell costs the plan. It must dominate every tiebreaker - a
        /// clearance deficit is at most InfluenceRadius, so anything above that is enough, and the
        /// slack is there so a plan cannot buy one hit with a hundred uncomfortable slots. </summary>
        [SerializeField, Min(1f)] private float _hitPenalty = 100000f;

        // GRACE - WHAT THE PLAN DOES WHEN NOTHING IS HAPPENING. Comfort is a CEILING, so in an open
        // stretch every reachable cell costs exactly the same and the plan has nothing to choose
        // between them; without these three it picks whichever the scan reached first, which is a
        // corner, and the bot reads as standing still for most of a level.
        //
        // ALL THREE ARE TIE-BREAKS AND MUST STAY SMALLER THAN THE SMALLEST REAL DISCOMFORT. Their sum
        // is bounded by WarmMath.GraceCeiling; against a comfort deficit of a couple of world units
        // that leaves about an order of magnitude of headroom, and against a hit, five.

        [Header("Grace")]

        /// <summary> How much room beyond comfort is still worth preferring, per world unit of
        /// clearance. What makes a route drift off a wall before the wall becomes dangerous. </summary>
        [SerializeField, Range(0f, 0.5f)] private float _opennessWeight = 0.02f;

        /// <summary> How much a good place in the frame is worth. The same term the reflex bot
        /// carries, for the same reason: the middle of the frame has the most ways out of it. </summary>
        [SerializeField, Range(0f, 1f)] private float _cameraBiasWeight = 0.15f;

        /// <summary> Where in the frame that is, as a fraction from centre to edge. </summary>
        [SerializeField, Range(0f, 1f)] private float _cameraSweetSpot = 0.5f;

        /// <summary> How far a slow drift may pull the route. Hashed from the level's own seed, so it
        /// replays exactly - this is movement rather than randomness. </summary>
        [SerializeField, Range(0f, 1f)] private float _wanderWeight = 0.1f;

        /// <summary> How long that drift takes to turn, in level seconds. </summary>
        [SerializeField, Min(0.1f)] private float _wanderPeriod = 2.5f;

        [Header("Budget")]

        /// <summary> How much memory the grids and the cost field may take together. A level that
        /// does not fit is planned at a coarser stride rather than refused - see
        /// <see cref="WarmMath.ResolveStride"/>. </summary>
        [SerializeField, Range(16, 1024)] private int _maxMemoryMb = 192;

        [Header("Verify")]

        /// <summary> Frames between two verification steps. 1 checks every frame the level will
        /// actually play. </summary>
        [SerializeField, Range(1, MaxStride)] private int _verifyStride = 1;

        /// <summary> Slots before a verified hit the FIRST hypothesis re-plans from. Each further
        /// hypothesis reaches this much further back again, because a hit is usually caused by a
        /// decision taken well before it - so looking wider is what makes the next attempt a
        /// different question rather than the same one asked twice. </summary>
        [SerializeField, Range(0, 512)] private int _repairSlotsBefore = 60;

        /// <summary> How far back the widening may go. The window's memory and its wall clock are both
        /// bounded by this, and so is how much of the level one hit is allowed to re-plan. </summary>
        [SerializeField, Range(0, 2048)] private int _repairSlotsBeforeMax = 360;

        /// <summary> Slots after it the repair pass re-plans to. </summary>
        [SerializeField, Range(0, 512)] private int _repairSlotsAfter = 30;

        /// <summary> How many DIFFERENT hypotheses a window may be tried with before the bake keeps
        /// the best one it found. Each reaches further back and plans differently - it is not a retry
        /// of the same computation, which would produce the same answer. </summary>
        [SerializeField, Range(0, 8)] private int _maxRepairPasses = 3;

        /// <summary> How long one window may be worked on, in milliseconds of bake time, before the
        /// bake keeps the best hypothesis so far and moves on. This is the ceiling on how long the
        /// loading screen can sit at one place: without it a dense section holds the playhead for as
        /// long as its hypotheses keep failing. </summary>
        [SerializeField, Range(100, 30000)] private int _repairWindowMs = 2000;

        /// <summary> Whether the repair pass may spend the dash. It is deliberately not available to
        /// the main plan: a dash cooldown is a state dimension, and multiplying every layer of a
        /// whole-level DP by it is exactly the memory this design cannot afford. A repair window is
        /// small enough to pay for it where it is actually needed. </summary>
        [SerializeField] private bool _repairWithDash = true;

        [Header("Diagnostics")]

        /// <summary> Print one line per bake naming what each phase took and what it predicts. </summary>
        [SerializeField] private bool _diagnostics = true;

        /// <summary> The tunables in the blittable form the bake and its jobs carry. </summary>
        public WarmRuntimeSettings ToRuntime()
        {
            var resolution = math.clamp(new int2(_resolution.x, _resolution.y),
                MinResolution, MaxResolution);

            return new WarmRuntimeSettings(
                resolution,
                math.clamp(_preferredStride, 1, MaxStride),
                math.max(_influenceRadius, 0f),
                _useTriangleDistance,
                math.saturate(_edgeWeight),
                math.max(_samplingMarginRadii, 0f),
                math.max(_comfortRadii, 0f),
                math.max(_hitPenalty, 1f),
                math.max(_opennessWeight, 0f),
                math.max(_cameraBiasWeight, 0f),
                math.saturate(_cameraSweetSpot),
                math.max(_wanderWeight, 0f),
                math.max(_wanderPeriod, 0.1f),
                math.clamp(_maxMemoryMb, 16, 1024),
                math.clamp(_verifyStride, 1, MaxStride),
                math.clamp(_repairSlotsBefore, 0, 512),
                math.max(math.clamp(_repairSlotsBeforeMax, 0, 2048),
                    math.clamp(_repairSlotsBefore, 0, 512)),
                math.clamp(_repairSlotsAfter, 0, 512),
                math.clamp(_maxRepairPasses, 0, 8),
                math.clamp(_repairWindowMs, 100, 30000),
                _repairWithDash,
                _diagnostics);
        }
    }
}

// Tuning lives in Assets/Settings/Game/WarmBotSettings.asset; Docs/Bots/WARM_BOT.md records what
// every one of these numbers was measured at and against which corpus level.
