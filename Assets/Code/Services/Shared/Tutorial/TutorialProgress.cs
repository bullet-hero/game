using System;
using BH.Services.Shared.Arena;
using Unity.Mathematics;

namespace BH.Services.Shared.Tutorial
{
    /// <summary> The tutorial's steps, in the order they are taught. </summary>
    public enum TutorialStep
    {
        /// <summary> Steer: travel a distance. </summary>
        Move = 0,

        /// <summary> Dash a few times. </summary>
        Dash = 1,

        /// <summary> Survive volleys for a while without a hit - dodging by walking. </summary>
        Dodge = 2,

        /// <summary> Survive closing rings, which have no walking answer: the only way out is a dash
        /// through the rim - <see cref="TutorialProgress.RingsNeeded"/> of them. </summary>
        DashThrough = 3,

        /// <summary> Pick a control mode - any confirm counts, the current one stays preselected. </summary>
        ChooseMode = 4,

        /// <summary> Finished: every step above has been passed. </summary>
        Done = 5,
    }

    /// <summary> What the tutorial reads each frame. Totals, not deltas, except for the time. </summary>
    public readonly struct TutorialSample
    {
        /// <summary> Seconds since the last sample. </summary>
        public readonly float DeltaTime;

        /// <summary> The avatar's total distance travelled (<c>AvatarController.DistanceMoved</c>). </summary>
        public readonly double Distance;

        /// <summary> The avatar's total dash count (<c>AvatarController.DashCount</c>). </summary>
        public readonly long DashCount;

        /// <summary> Whether the avatar took a hit since the last sample. </summary>
        public readonly bool Damaged;

        /// <summary> Hazards alive in the arena right now. </summary>
        public readonly int HazardsAlive;

        /// <summary> Whether the player confirmed a control mode since the last sample. </summary>
        public readonly bool ModeConfirmed;

        /// <summary> Whether the avatar died since the last sample. </summary>
        public readonly bool Died;

        public TutorialSample(float deltaTime, double distance, long dashCount, bool damaged,
            int hazardsAlive, bool modeConfirmed, bool died = false)
        {
            DeltaTime = deltaTime;
            Distance = distance;
            DashCount = dashCount;
            Damaged = damaged;
            HazardsAlive = hazardsAlive;
            ModeConfirmed = modeConfirmed;
            Died = died;
        }
    }

    /// <summary> What one <see cref="TutorialProgress.Advance"/> asks of its owner. </summary>
    public readonly struct TutorialTick
    {
        /// <summary> The step moved on this tick. </summary>
        public readonly bool StepChanged;

        /// <summary> The owner should fire <see cref="Attack"/> into the arena now. </summary>
        public readonly bool Fire;

        public readonly ArenaAttackKind Attack;

        /// <summary> The current step was just set back - by a hit, a death or a ring that ran out -
        /// the moment to tell the player. </summary>
        public readonly bool Failed;

        private readonly float _pace;

        public TutorialTick(bool stepChanged, bool fire, ArenaAttackKind attack, bool failed = false,
            float pace = 1f)
        {
            StepChanged = stepChanged;
            Fire = fire;
            Attack = attack;
            Failed = failed;
            _pace = pace;
        }

        /// <summary> How fast the fired wave moves against its own tuning, 1 being unchanged. A
        /// default tick reads 1. </summary>
        public float Pace => _pace > 0f ? _pace : 1f;
    }

    // PURE ON PURPOSE: no avatar, no arena, no clock - a sample in, a tick out. That is what lets
    // every step be driven through to the end by a plain EditMode test, and what keeps the sandbox
    // screen a thin adapter that reads the avatar, fires what it is told and draws the check marks.
    //
    // A STEP MEASURES FROM ITS OWN START. Distance and dashes arrive as totals the avatar has been
    // counting since the level began, so each step records the totals it was entered with on its
    // first sample and compares against those - the player who wandered around the arena before
    // opening the tutorial still has to do the step.
    //
    // A SETBACK RESTARTS THE STEP IT HAPPENED IN, never the tutorial: Dodge's timer goes back to zero
    // on a hit, a failed ring is fired again once the old one has cleared, and a death starts
    // whatever step it happened in from scratch. Throwing the player back to Move for a hit taken
    // while learning to dash would teach nothing.
    //
    // STEPS CAN BE PLAYED IN ANY ORDER (Select), and the tutorial is DONE only once every one of them
    // has been passed: passing a step moves on to the next one not yet passed, wrapping round, so a
    // player who jumped ahead is brought back to what they skipped. A setback marks its step failed
    // until that step is passed - what the panel paints red.

    /// <summary> The tutorial's state machine: which step the player is on and when it is done. </summary>
    public sealed class TutorialProgress
    {
        /// <summary> World units the Move step asks for - about one arena width. </summary>
        public const float MoveDistance = 18f;

        /// <summary> Dashes the Dash step asks for - one could be an accident, three are a gesture. </summary>
        public const int DashesNeeded = 3;

        /// <summary> Seconds of volleys the Dodge step asks the player to survive untouched. </summary>
        public const float DodgeSeconds = 10f;

        /// <summary> Seconds between two volleys during Dodge. </summary>
        public const float DodgeFireGap = 1.8f;

        /// <summary> How fast Dodge's volleys move against the arena's own tuning - slower, since
        /// they are the first thing the player ever dodges. </summary>
        public const float DodgePace = 0.6f;

        /// <summary> Seconds a fired ring may take to show up before it is fired again - an arena at
        /// its cap refuses a wave rather than queueing it. </summary>
        public const float RefireSeconds = 1f;

        /// <summary> Rings the Dash-through step asks the player to pass - one could be luck, two
        /// are the gesture. The rings go up exactly as before; only the count changed, and a failed
        /// ring does not take a passed one back. </summary>
        public const int RingsNeeded = 2;

        private const int StepCount = (int)TutorialStep.Done;

        private readonly bool[] _passed = new bool[StepCount];
        private readonly bool[] _failed = new bool[StepCount];

        private bool _entered;
        private double _startDistance;
        private long _startDashes;
        private float _timer;
        private float _sinceFire;
        private bool _fired;
        private bool _waveSeen;
        private bool _dashed;
        private bool _hit;
        private int _rings;

        /// <summary> The step the player is on. </summary>
        public TutorialStep Step { get; private set; }

        /// <summary> Whether every step is done. </summary>
        public bool IsDone => Step == TutorialStep.Done;

        /// <summary> How far into the current step the player is, 0 to 1 - for the steps that have a
        /// measure; the others read 0 until they are done. </summary>
        public float StepFraction { get; private set; }

        /// <summary> Whether <paramref name="step"/> has been passed since the last restart. </summary>
        public bool IsPassed(TutorialStep step) => IsStep(step) && _passed[(int)step];

        /// <summary> Whether <paramref name="step"/> was set back and has not been passed since. </summary>
        public bool IsFailed(TutorialStep step) => IsStep(step) && _failed[(int)step];

        /// <summary> Back to the first step, nothing passed. </summary>
        public void Restart()
        {
            Array.Clear(_passed, 0, StepCount);
            Array.Clear(_failed, 0, StepCount);
            Select(TutorialStep.Move);
        }

        /// <summary> Jumps to <paramref name="step"/>, passed or not, and plays it from its start.
        /// What was passed stays passed. </summary>
        public void Select(TutorialStep step)
        {
            if (!IsStep(step)) return;

            Step = step;
            StepFraction = 0f;
            _entered = false;
        }

        /// <summary> Feeds one frame and reports what the owner has to do about it. </summary>
        public TutorialTick Advance(in TutorialSample sample)
        {
            if (IsDone) return default;

            // A death comes before everything else in the frame: it ends the attempt, whatever the
            // same frame would otherwise have counted.
            if (sample.Died) return SetBack();

            if (!_entered) Enter(sample);
            _timer += sample.DeltaTime;

            var step = Step;
            var tick = AdvanceStep(sample);
            if (tick.Failed) _failed[(int)step] = true;
            return tick;
        }

        private TutorialTick AdvanceStep(in TutorialSample sample)
        {
            switch (Step)
            {
                case TutorialStep.Move:
                    StepFraction = (float)math.saturate((sample.Distance - _startDistance) / MoveDistance);
                    return StepFraction >= 1f ? Next() : default;

                case TutorialStep.Dash:
                    StepFraction = math.saturate((float)(sample.DashCount - _startDashes) / DashesNeeded);
                    return StepFraction >= 1f ? Next() : default;

                case TutorialStep.Dodge:
                    return AdvanceDodge(sample);

                case TutorialStep.DashThrough:
                    return AdvanceDashThrough(sample);

                case TutorialStep.ChooseMode:
                    return sample.ModeConfirmed ? Next() : default;

                default:
                    return default;
            }
        }

        private TutorialTick AdvanceDodge(in TutorialSample sample)
        {
            var failed = sample.Damaged && _timer > sample.DeltaTime;
            if (sample.Damaged) _timer = 0f;
            StepFraction = math.saturate(_timer / DodgeSeconds);
            if (_timer >= DodgeSeconds) return Next();

            _sinceFire += sample.DeltaTime;
            if (_sinceFire < DodgeFireGap) return new TutorialTick(false, false, default, failed);

            _sinceFire = 0f;
            return new TutorialTick(false, true, ArenaAttackKind.Volley, failed, DodgePace);
        }

        // The ring's own life is the arena's business, so its measure is in stages rather than in
        // time: per ring, a third for it being up, two thirds once the dash is in, whole on the pass,
        // and RingsNeeded of those make the bar. A hit empties the current ring's share again, which
        // is what the bar has to say at that moment; rings already passed stay counted.
        private TutorialTick AdvanceDashThrough(in TutorialSample sample)
        {
            if (sample.HazardsAlive > 0) _waveSeen = true;
            if (sample.DashCount > _startDashes) _dashed = true;

            var failed = sample.Damaged && !_hit;
            if (sample.Damaged) _hit = true;

            var stage = _hit || !_waveSeen ? 0f : _dashed ? 2f / 3f : 1f / 3f;
            StepFraction = (_rings + stage) / RingsNeeded;

            if (_waveSeen && sample.HazardsAlive == 0)
            {
                if (_dashed && !_hit && ++_rings >= RingsNeeded) return Next();

                // The ring has cleared, so the next one can go up without two overlapping. A ring
                // that simply ran out with no dash is a failure the player has not been told about.
                failed |= !_dashed && !_hit;
                StepFraction = (float)_rings / RingsNeeded;
                ResetWave(sample.DashCount);
            }

            var refire = _fired && !_waveSeen && _timer >= RefireSeconds;
            if (_fired && !refire) return new TutorialTick(false, false, default, failed);

            _fired = true;
            _timer = 0f;
            return new TutorialTick(false, true, ArenaAttackKind.ClosingRing, failed);
        }

        private TutorialTick SetBack()
        {
            _failed[(int)Step] = true;
            _entered = false;
            StepFraction = 0f;
            return new TutorialTick(false, false, default, failed: true);
        }

        private void Enter(in TutorialSample sample)
        {
            _entered = true;
            _startDistance = sample.Distance;
            _timer = 0f;
            _sinceFire = DodgeFireGap; // the first volley goes up at once rather than one gap later
            StepFraction = 0f;
            _rings = 0;
            ResetWave(sample.DashCount);
        }

        private void ResetWave(long dashCount)
        {
            _startDashes = dashCount;
            _fired = false;
            _waveSeen = false;
            _dashed = false;
            _hit = false;
        }

        private TutorialTick Next()
        {
            _passed[(int)Step] = true;
            _failed[(int)Step] = false;

            Step = NextOpen(Step);
            StepFraction = IsDone ? 1f : 0f;
            _entered = false;
            return new TutorialTick(true, false, default);
        }

        // The first step after `from` not yet passed, wrapping round to Move; Done once there is none.
        private TutorialStep NextOpen(TutorialStep from)
        {
            for (var i = 1; i <= StepCount; i++)
            {
                var candidate = ((int)from + i) % StepCount;
                if (!_passed[candidate]) return (TutorialStep)candidate;
            }

            return TutorialStep.Done;
        }

        private static bool IsStep(TutorialStep step) => step >= TutorialStep.Move && step < TutorialStep.Done;
    }
}