using BH.Services.Shared.Arena;
using Unity.Mathematics;

namespace BH.Services.Shared.Tutorial
{
    /// <summary> The tutorial's steps, in the order they are taught. </summary>
    public enum TutorialStep
    {
        /// <summary> Steer: travel a distance. </summary>
        Move = 0,

        /// <summary> Dash once. </summary>
        Dash = 1,

        /// <summary> Survive volleys for a while without a hit - dodging by walking. </summary>
        Dodge = 2,

        /// <summary> Survive a closing ring, which has no walking answer: the only way out is a dash
        /// through its rim. </summary>
        DashThrough = 3,

        /// <summary> Pick a control mode - any confirm counts, the current one stays preselected. </summary>
        ChooseMode = 4,

        /// <summary> Finished. </summary>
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

        public TutorialSample(float deltaTime, double distance, long dashCount, bool damaged,
            int hazardsAlive, bool modeConfirmed)
        {
            DeltaTime = deltaTime;
            Distance = distance;
            DashCount = dashCount;
            Damaged = damaged;
            HazardsAlive = hazardsAlive;
            ModeConfirmed = modeConfirmed;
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

        /// <summary> The current step was just set back by a hit - the moment to tell the player. </summary>
        public readonly bool Failed;

        public TutorialTick(bool stepChanged, bool fire, ArenaAttackKind attack, bool failed = false)
        {
            StepChanged = stepChanged;
            Fire = fire;
            Attack = attack;
            Failed = failed;
        }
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
    // A HIT RESTARTS THE STEP IT HAPPENED IN, never the tutorial: Dodge's timer goes back to zero, a
    // failed ring is fired again once the old one has cleared. Throwing the player back to Move for a
    // hit taken while learning to dash would teach nothing.

    /// <summary> The tutorial's state machine: which step the player is on and when it is done. </summary>
    public sealed class TutorialProgress
    {
        /// <summary> World units the Move step asks for - about one arena width. </summary>
        public const float MoveDistance = 18f;

        /// <summary> Seconds of volleys the Dodge step asks the player to survive untouched. </summary>
        public const float DodgeSeconds = 6f;

        /// <summary> Seconds between two volleys during Dodge. </summary>
        public const float DodgeFireGap = 1.5f;

        /// <summary> Seconds a fired ring may take to show up before it is fired again - an arena at
        /// its cap refuses a wave rather than queueing it. </summary>
        public const float RefireSeconds = 1f;

        private bool _entered;
        private double _startDistance;
        private long _startDashes;
        private float _timer;
        private float _sinceFire;
        private bool _fired;
        private bool _waveSeen;
        private bool _dashed;
        private bool _hit;

        /// <summary> The step the player is on. </summary>
        public TutorialStep Step { get; private set; }

        /// <summary> Whether every step is done. </summary>
        public bool IsDone => Step == TutorialStep.Done;

        /// <summary> How far into the current step the player is, 0 to 1 - for the steps that have a
        /// measure; the others read 0 until they are done. </summary>
        public float StepFraction { get; private set; }

        /// <summary> Back to the first step. </summary>
        public void Restart()
        {
            Step = TutorialStep.Move;
            StepFraction = 0f;
            _entered = false;
        }

        /// <summary> Feeds one frame and reports what the owner has to do about it. </summary>
        public TutorialTick Advance(in TutorialSample sample)
        {
            if (IsDone) return default;

            if (!_entered) Enter(sample);
            _timer += sample.DeltaTime;

            switch (Step)
            {
                case TutorialStep.Move:
                    StepFraction = (float)math.saturate((sample.Distance - _startDistance) / MoveDistance);
                    return StepFraction >= 1f ? Next() : default;

                case TutorialStep.Dash:
                    return sample.DashCount > _startDashes ? Next() : default;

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
            return new TutorialTick(false, true, ArenaAttackKind.Volley, failed);
        }

        // The ring's own life is the arena's business, so its measure is in stages rather than in
        // time: a third for the ring being up, two thirds once the dash is in, whole on the pass. A
        // hit empties it again, which is what the bar has to say at that moment.
        private TutorialTick AdvanceDashThrough(in TutorialSample sample)
        {
            if (sample.HazardsAlive > 0) _waveSeen = true;
            if (sample.DashCount > _startDashes) _dashed = true;

            var failed = sample.Damaged && !_hit;
            if (sample.Damaged) _hit = true;

            StepFraction = _hit || !_waveSeen ? 0f : _dashed ? 2f / 3f : 1f / 3f;

            if (_waveSeen && sample.HazardsAlive == 0)
            {
                if (_dashed && !_hit) return Next();

                // The ring has cleared, so the next one can go up without two overlapping. A ring
                // that simply ran out with no dash is a failure the player has not been told about.
                failed |= !_hit;
                ResetWave(sample.DashCount);
            }

            var refire = _fired && !_waveSeen && _timer >= RefireSeconds;
            if (_fired && !refire) return new TutorialTick(false, false, default, failed);

            _fired = true;
            _timer = 0f;
            return new TutorialTick(false, true, ArenaAttackKind.ClosingRing, failed);
        }

        private void Enter(in TutorialSample sample)
        {
            _entered = true;
            _startDistance = sample.Distance;
            _timer = 0f;
            _sinceFire = DodgeFireGap; // the first volley goes up at once rather than one gap later
            StepFraction = 0f;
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
            Step++;
            StepFraction = IsDone ? 1f : 0f;
            _entered = false;
            return new TutorialTick(true, false, default);
        }
    }
}
