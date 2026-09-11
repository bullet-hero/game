using System;
using BH.Core.Utils;
using BH.GamePlayer.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.Statistics;
using UniRx;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.Game.Services
{
    // WHERE A RUN BEGINS AND ENDS, and nothing else. Everything it computes lives in
    // RunAccumulator/StatisticsMath (Services.Shared) so it can be tested in the ordinary EditMode
    // lane; what stays here is the wiring, which is the part that has to answer three traps in the
    // player lifecycle. All three are properties of events this service does not own:
    //
    // (1) LevelStopped FIRES ON A RESTART. Restart, RestartFrom and RestartFromCheckpoint all call
    //     Stop() and then Resume(), synchronously, so LevelStopped and LevelStarted arrive in the
    //     same frame. The close is therefore DEFERRED by one frame: if a LevelStarted arrives first
    //     it was a restart, and if the next Tick arrives first the run really did end. Nothing in
    //     PlayerService had to change for this, and no restart can be miscounted as a clear.
    //
    // (2) A DEATH DOES NOT END A RUN under the default settings - the level rewinds to its last
    //     checkpoint, GameCycleService.Start() hands the lives back, and play carries on. So deaths
    //     are counted from GameDeath rather than inferred from an ending, progress is a maximum so
    //     the rewind cannot lower it, and the life count is read at the close.
    //
    // (3) AN EDITOR ROUND TRIP NEVER INITIALIZES THE LEVEL, so LevelInitialized does not fire and
    //     nothing here may hang off it. The level identity is read at LevelStarted, which fires on
    //     every path in, and the final close hangs off Dispose rather than off LevelDisposed.
    //
    // WHAT IS NOT HERE: the menu background arena. It runs in MenuScope and this service is
    // registered only in GameScope, so the arena cannot reach the statistics at all - a structural
    // answer rather than a launch-source check that someone has to remember to write.

    /// <summary> Collects one run at a time and hands it to the statistics service. </summary>
    public class GameStatisticsService : IInitializable, ITickable, IDisposable
    {
        private readonly GameData _gameData;
        private readonly PlayData _playData;
        private readonly PlayerService _player;
        private readonly GameCycleService _cycle;
        private readonly CheckpointService _checkpoints;
        private readonly GameAvatarService _avatar;
        private readonly StatisticsService _statistics;

        private readonly RunAccumulator _accumulator = new();
        private readonly CompositeDisposable _disposables = new();

        private bool _pendingClose;
        private float _lastSampleTime;
        private int _lastSimulatedFrame;

        /// <summary> The run being played, or the one that just finished. What the result screen
        /// reads. </summary>
        public RunSnapshot CurrentRun => _accumulator.Peek();

        public GameStatisticsService(GameData gameData, PlayData playData, PlayerService player,
            GameCycleService cycle, CheckpointService checkpoints, GameAvatarService avatar,
            StatisticsService statistics)
        {
            _gameData = gameData;
            _playData = playData;
            _player = player;
            _cycle = cycle;
            _checkpoints = checkpoints;
            _avatar = avatar;
            _statistics = statistics;
        }

        public void Initialize()
        {
            _lastSampleTime = Time.realtimeSinceStartup;

            _player.LevelStarted.Subscribe(_ => OnLevelStarted()).AddTo(_disposables);
            _player.LevelStopped.Subscribe(_ => OnLevelStopped()).AddTo(_disposables);
            _player.LevelSimulated.Subscribe(_ => OnLevelSimulated()).AddTo(_disposables);

            _cycle.GameDamage.Subscribe(_ => OnDamage()).AddTo(_disposables);
            _cycle.GameDeath.Subscribe(_ => OnDeath()).AddTo(_disposables);
            _checkpoints.Respawned.Subscribe(_ => OnRespawned()).AddTo(_disposables);

            // A visit to the game screen, not an attempt - the two differ by every restart.
            SubmitSession();
        }

        public void Dispose()
        {
            // The last chance to close: an editor round trip fires no LevelDisposed, and leaving on
            // the pause menu leaves a run open that nothing else will ever end.
            ResolvePendingClose(RunOutcome.Quit);
            if (_accumulator.IsOpen) CloseRun(RunOutcome.Quit);

            _statistics.SetRunActive(false);
            _disposables.Dispose();
        }

        #region Lifecycle

        private void SubmitSession()
        {
            if (!TryGetLevelId(out var levelId)) return;

            var meta = _gameData.MetaInfo.Meta;
            _statistics.SubmitLevelSession(levelId, meta?.LevelName, meta?.LevelVersion);
        }

        private void OnLevelStarted()
        {
            // Arriving here with a close still pending means the stop and the start landed in one
            // frame, which is what a restart looks like from the outside.
            ResolvePendingClose(RunOutcome.Restarted);

            if (!TryGetLevelId(out var levelId)) return;

            var info = _gameData.PlayerInfo;
            _accumulator.Begin(levelId, StatisticsMath.ProfileOf(info), _player.FrameDuration,
                (int)_player.CurrentSeed, _cycle.LifeCount,
                _avatar.Controller?.DashCount ?? 0L, _avatar.Controller?.DistanceMoved ?? 0.0);

            _lastSampleTime = Time.realtimeSinceStartup;
            _lastSimulatedFrame = _playData.frameLevel;
            _statistics.SetRunActive(true);
        }

        private void OnLevelStopped()
        {
            if (!_accumulator.IsOpen) return;

            // Sampled here rather than only in Tick, so the last frame of the run is the one the
            // level actually ended on.
            _accumulator.SampleFrame(_playData.frameLevel);
            _accumulator.SetLivesLeft(_cycle.LifeCount);

            _pendingClose = true;
            _statistics.SetRunActive(false);
        }

        private void OnLevelSimulated()
        {
            if (!_accumulator.IsOpen) return;

            var frame = _playData.frameLevel;
            _accumulator.SampleFrame(frame);

            // Frames SIMULATED, not frames reached: a run that rewinds plays parts of the level
            // more than once, and only the forward difference is new work.
            var advanced = frame - _lastSimulatedFrame;
            if (advanced > 0) _accumulator.AddSimulatedFrames(advanced);
            _lastSimulatedFrame = frame;
        }

        public void Tick()
        {
            var now = Time.realtimeSinceStartup;
            var delta = now - _lastSampleTime;
            _lastSampleTime = now;

            // The close deferred from LevelStopped. Reaching a Tick without a LevelStarted in
            // between means no restart followed, so the run really did end - and whether it ended
            // well is what the avatar was still alive at the moment it stopped.
            if (_pendingClose)
            {
                _pendingClose = false;
                CloseRun(_cycle.IsAlive ? RunOutcome.Cleared : RunOutcome.Ended);
                return;
            }

            if (!_accumulator.IsOpen) return;

            // REAL seconds, and only while the level is actually running. The level clock is bent by
            // the launch speed and by the checkpoint ramp, so it answers "how much level was played"
            // rather than "how long the player sat there" - and a paused run is neither.
            if (delta <= 0f || delta > 10f) return;
            if (!_player.IsStarted || !_playData.playLevel) return;

            _accumulator.AddRealSeconds(delta);
            _accumulator.SetAvatarTotals(_avatar.Controller?.DashCount ?? 0L,
                _avatar.Controller?.DistanceMoved ?? 0.0);
        }

        #endregion

        #region Events

        private void OnDamage()
        {
            _accumulator.AddHit(_playData.frameLevel);
            _accumulator.SetLivesLeft(_cycle.LifeCount);
        }

        // The checkpoint is resolved from the FRAME rather than read off CheckpointService.Reached:
        // that service updates its own reached checkpoint in its own Tick, and the order of two
        // tickables is not something either of them may rely on.
        private void OnDeath()
        {
            var frame = _playData.frameLevel;
            var checkpointFrame = FrameRules.NoFrame;
            var hasCheckpoint = false;

            if (_checkpoints.Enabled && _gameData.ValidLevel
                && CheckpointMath.TryGetReached(_gameData.Level.Game.Events.Checkpoints, frame,
                    out var checkpoint))
            {
                hasCheckpoint = true;
                checkpointFrame = CheckpointMath.ResolveFrame(checkpoint, _player.FrameDuration);
            }

            _accumulator.AddDeath(frame, checkpointFrame, hasCheckpoint);
        }

        private void OnRespawned()
        {
            _accumulator.AddCheckpointRestart();
            _accumulator.SetLivesLeft(_cycle.LifeCount);
        }

        #endregion

        #region Closing

        private void ResolvePendingClose(RunOutcome outcome)
        {
            if (!_pendingClose) return;

            _pendingClose = false;
            CloseRun(outcome);
        }

        private void CloseRun(RunOutcome outcome)
        {
            if (!_accumulator.IsOpen) return;

            _accumulator.SetAvatarTotals(_avatar.Controller?.DashCount ?? 0L,
                _avatar.Controller?.DistanceMoved ?? 0.0);

            var snapshot = _accumulator.Close(outcome);
            _statistics.SetRunActive(false);

            var meta = _gameData.MetaInfo.Meta;
            _statistics.SubmitRun(snapshot, _accumulator, MayRecord(), meta?.LevelName,
                meta?.LevelVersion);
        }

        // THE EDITOR RULE, and the one judgement call this service makes. A run launched from the
        // editor plays a level that exists only in memory and differs from the file on disk, so a
        // record set on it is reproducible by nobody - not even by the author after one undo. It
        // still counts towards how much the level was played, because that is honest; it may not
        // set a record, a best progress or a first clear.
        private bool MayRecord()
        {
            if (!_gameData.PlayerInfo.Initialized) return true;

            return _gameData.PlayerInfo.LaunchSource is LaunchSource.Menu or LaunchSource.Unknown;
        }

        private bool TryGetLevelId(out LevelId levelId)
        {
            levelId = LevelId.Null;

            var meta = _gameData.MetaInfo.Meta;
            if (meta == null) return false;

            levelId = meta.LevelId;
            return levelId.IsEnabled();
        }

        #endregion
    }
}
