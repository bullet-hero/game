using System.Collections.Generic;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Statistics;
using BH.SDK.Rules;

namespace BH.Services.Shared.Statistics
{
    // ONE RUN, ACCUMULATED. Deliberately pure C#: no UnityEngine, no VContainer, no UniRx, and no
    // clock of its own - every number is handed in by the caller. That is what makes the three
    // traps this subsystem is built around testable at all, since the service wiring them up lives
    // in Services.Game, whose only test assembly is the PlayMode bot corpus.
    //
    // THE THREE TRAPS, and how the shape of this type answers each:
    //
    // (1) LevelStopped fires on a RESTART as well as on a real ending, because all three restart
    //     paths go through Stop(). So this type never infers an outcome - Close takes it as an
    //     argument, and deciding it is the caller's job (it defers by a frame and lets an incoming
    //     LevelStarted say "that was a restart").
    //
    // (2) A death does NOT end a run under the default settings: the level rewinds to its last
    //     checkpoint, GameCycleService.Start() hands the lives back, and play continues. So deaths
    //     are counted as they happen rather than derived from the ending, progress is a MAXIMUM so
    //     a rewind cannot lower it, and lives are read at Close rather than accumulated.
    //
    // (3) An Editor-to-Game round trip never initializes the level, so nothing here may be built
    //     from a load event. Begin takes everything it needs.
    //
    // Dashes and distance arrive as RUNNING TOTALS from the avatar rather than as events, and the
    // deltas are taken here: the avatar counts them anyway, and an event per dash would be a
    // subscription that has to be torn down on a screen the player leaves mid-dash.

    /// <summary> Accumulates one run. Pure logic - the caller supplies every number and the clock. </summary>
    public sealed class RunAccumulator
    {
        private readonly int[] _deathBuckets = new int[StatisticsRules.BucketCount];
        private readonly int[] _hitBuckets = new int[StatisticsRules.BucketCount];
        private readonly Dictionary<int, int> _deathsByCheckpoint = new();

        private LevelId _levelId;
        private RunProfile _profile;
        private RunOutcome _outcome;

        private int _frameDuration;
        private int _bestFrame;
        private int _lastHitFrame;
        private int _longestCleanFrames;

        private int _hits;
        private int _deaths;
        private int _checkpointRestarts;
        private int _deathsBeforeCheckpoint;
        private int _livesLeft;
        private int _seed;

        private double _realSeconds;
        private long _framesSimulated;

        private long _dashesAtStart;
        private double _distanceAtStart;
        private long _dashes;
        private double _distance;

        /// <summary> Whether a run is being accumulated right now. </summary>
        public bool IsOpen => _outcome == RunOutcome.Open && _frameDuration > 0;

        public RunOutcome Outcome => _outcome;
        public LevelId LevelId => _levelId;
        public RunProfile Profile => _profile;

        public IReadOnlyList<int> DeathBuckets => _deathBuckets;
        public IReadOnlyList<int> HitBuckets => _hitBuckets;
        public IReadOnlyDictionary<int, int> DeathsByCheckpoint => _deathsByCheckpoint;
        public int DeathsBeforeCheckpoint => _deathsBeforeCheckpoint;

        /// <summary> The level length this run is measured against. </summary>
        public int FrameDuration => _frameDuration;

        public RunAccumulator()
        {
            Reset();
        }

        /// <summary> Starts a run. Everything the run needs to know is passed here, since the load
        /// events it might otherwise be built from do not fire on every path into a level. </summary>
        public void Begin(LevelId levelId, in RunProfile profile, int frameDuration, int seed,
            int livesAtStart, long dashesSoFar, double distanceSoFar)
        {
            Reset();

            _levelId = levelId;
            _profile = profile;
            _frameDuration = frameDuration < 0 ? 0 : frameDuration;
            _seed = seed;
            _livesLeft = livesAtStart;
            _dashesAtStart = dashesSoFar;
            _distanceAtStart = distanceSoFar;
            _outcome = RunOutcome.Open;
        }

        /// <summary> Reports where the playhead is. Called every simulated frame and again at the
        /// moment the run closes, so nothing is lost between the last tick and the ending. </summary>
        public void SampleFrame(int frame)
        {
            if (!IsOpen) return;
            if (frame < FrameRules.MinFrame) frame = FrameRules.MinFrame;

            if (frame > _bestFrame) _bestFrame = frame;

            // The clean streak is measured against the FURTHEST point reached rather than against
            // the current one: after a rewind the player is replaying ground they already covered,
            // and counting it again would let a long enough grind manufacture any streak.
            var clean = _bestFrame - _lastHitFrame;
            if (clean > _longestCleanFrames) _longestCleanFrames = clean;
        }

        /// <summary> Adds simulated frames. Not the same as progress: a run that rewinds plays parts
        /// of the level more than once, and both numbers are worth having. </summary>
        public void AddSimulatedFrames(long frames)
        {
            if (!IsOpen || frames <= 0) return;
            _framesSimulated += frames;
        }

        /// <summary> Adds wall-clock time. Real seconds, because the level clock is bent by the
        /// launch speed and by the checkpoint ramp and would answer a different question. </summary>
        public void AddRealSeconds(double seconds)
        {
            if (!IsOpen || seconds <= 0.0) return;
            _realSeconds += seconds;
        }

        /// <summary> Records a hit at a frame. </summary>
        public void AddHit(int frame)
        {
            if (!IsOpen) return;

            _hits++;
            _lastHitFrame = _bestFrame;
            AddToBucket(_hitBuckets, frame);
        }

        // The checkpoint is passed in rather than looked up, and it is resolved from the FRAME at
        // the moment of death rather than read off the checkpoint service: that service updates its
        // own reached checkpoint in its own tick, and the order of two tickables is not a contract.

        /// <summary> Records a death at a frame, filed against the checkpoint behind it. </summary>
        public void AddDeath(int frame, int checkpointFrame, bool hasCheckpoint)
        {
            if (!IsOpen) return;

            _deaths++;
            AddToBucket(_deathBuckets, frame);

            if (!hasCheckpoint)
            {
                _deathsBeforeCheckpoint++;
                return;
            }

            _deathsByCheckpoint.TryGetValue(checkpointFrame, out var count);
            _deathsByCheckpoint[checkpointFrame] = count + 1;
        }

        /// <summary> Records that the run resumed from a checkpoint. </summary>
        public void AddCheckpointRestart()
        {
            if (!IsOpen) return;
            _checkpointRestarts++;
        }

        /// <summary> Reports the current life count. Read rather than accumulated, because a
        /// checkpoint respawn hands the lives back inside the same run. </summary>
        public void SetLivesLeft(int lives)
        {
            if (!IsOpen) return;
            _livesLeft = lives < 0 ? 0 : lives;
        }

        /// <summary> Reports the avatar running totals; the deltas since Begin are what the run
        /// gets credited with. </summary>
        public void SetAvatarTotals(long dashesSoFar, double distanceSoFar)
        {
            if (!IsOpen) return;

            var dashes = dashesSoFar - _dashesAtStart;
            var distance = distanceSoFar - _distanceAtStart;

            // A counter that went backwards means the avatar was rebuilt under us (a new level, a
            // respawn that reset it). Rebasing beats crediting a negative delta.
            if (dashes < 0 || distance < 0.0)
            {
                _dashesAtStart = dashesSoFar;
                _distanceAtStart = distanceSoFar;
                return;
            }

            _dashes = dashes;
            _distance = distance;
        }

        /// <summary> Closes the run and returns what it amounted to. Idempotent: closing twice
        /// returns the same snapshot rather than a second, emptier one. </summary>
        public RunSnapshot Close(RunOutcome outcome)
        {
            if (_outcome == RunOutcome.Open)
                _outcome = outcome == RunOutcome.Open ? RunOutcome.Quit : outcome;

            return Build();
        }

        /// <summary> The run so far, without closing it. What the result screen reads. </summary>
        public RunSnapshot Peek() => Build();

        public void Reset()
        {
            for (var i = 0; i < _deathBuckets.Length; i++) _deathBuckets[i] = 0;
            for (var i = 0; i < _hitBuckets.Length; i++) _hitBuckets[i] = 0;
            _deathsByCheckpoint.Clear();

            _levelId = LevelId.Null;
            _profile = default;
            _outcome = RunOutcome.Open;

            _frameDuration = 0;
            // No progress yet; the hit marker starts on the level's first frame so that the clean
            // streak of a run that has never been hit is measured from the beginning of the level.
            _bestFrame = FrameRules.NoFrame;
            _lastHitFrame = FrameRules.MinFrame;
            _longestCleanFrames = 0;

            _hits = 0;
            _deaths = 0;
            _checkpointRestarts = 0;
            _deathsBeforeCheckpoint = 0;
            _livesLeft = 0;
            _seed = 0;

            _realSeconds = 0.0;
            _framesSimulated = 0L;

            _dashesAtStart = 0L;
            _distanceAtStart = 0.0;
            _dashes = 0L;
            _distance = 0.0;
        }

        // A CLEARED RUN IS 100%, STATED RATHER THAN COMPUTED. The arithmetic already lands on 1 for a
        // run standing on the last frame, but what the run reached and what ENDED it are two different
        // facts, and only the second one is the promise on the result screen: "cleared" and "99.x%"
        // side by side is the contradiction this belongs to, whatever a rounding or a clamp does to
        // the frame the level happened to stop on.
        private RunSnapshot Build() =>
            new(_levelId, _profile, _outcome, _bestFrame,
                _outcome.IsCleared() ? 1f : StatisticsMath.ProgressOf(_bestFrame, _frameDuration),
                _hits, _deaths, (int)_dashes, _checkpointRestarts, _livesLeft, _longestCleanFrames,
                _realSeconds, _framesSimulated, _distance, _seed, _frameDuration);

        private void AddToBucket(int[] buckets, int frame)
        {
            var bucket = StatisticsMath.BucketOf(frame, _frameDuration, buckets.Length);
            if (bucket < 0) return;
            buckets[bucket]++;
        }
    }
}
