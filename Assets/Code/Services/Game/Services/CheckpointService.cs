using System;
using BH.Core.Utils;
using BH.SDK.Models.Events;
using BH.SDK.Rules;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Shared.Logging;
using UniRx;
using Unity.Mathematics;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.Game.Services
{
    // WHAT A CHECKPOINT DOES, in the one place that decides it. The data has existed since the format
    // did and nothing consumed it: a death stopped playback and opened the result window, whatever
    // the level had authored. Three things had to meet for that to change - which checkpoint a run
    // has reached, what a death does about it, and where the avatar comes back.
    //
    // THE REACHED CHECKPOINT IS DERIVED, NEVER ACCUMULATED. It is a pure function of the playhead
    // (the latest active checkpoint at or before it), so a respawn seeking BACKWARDS needs nothing
    // undone, and a scrub, a restart or an editor round trip cannot leave a stale one behind. The
    // launch's own UseCheckpoints is folded in here rather than at each reader: off, no checkpoint is
    // ever reached, and every path below falls back to the level's start.
    //
    // A DEATH TAKES ONE OF TWO ROUTES, and the player picks which (UserSettings.Interface
    // .OpenMenuOnLose, off by default). On, playback stops and GameResultView appears exactly as it
    // always did. Off, the run rewinds itself: the level clock eases to a stop over RampSeconds, the
    // playhead jumps to the checkpoint, and the clock eases back up to the speed the run was launched
    // at. The ramp is measured in REAL time - it is a transition between two states of the level
    // clock and cannot be measured by the clock it is slowing down.
    //
    // NOTHING HERE TOUCHES THE SIMULATION. The slowdown is PlayData.speedModifier, which the level
    // clock and every AudioSource's pitch already read, so the music bends down with the level for
    // free and a speedModifier of 0 pauses it (see AudioProvider.UpdateSources). The respawn is a
    // seek plus one position written into the avatar controller. LevelPlayer.Simulate is unchanged.

    /// <summary>
    /// Rewinds a lost run to the checkpoint it reached, instead of ending it.
    /// </summary>
    public class CheckpointService : ITickable, IDisposable
    {
        /// <summary> Seconds the level clock takes to stop, and to come back up again. Real time. </summary>
        public const float RampSeconds = 0.5f;

        private readonly GameData _gameData;
        private readonly PlayData _playData;
        private readonly PlayerService _player;
        private readonly GameCycleService _cycle;
        private readonly GameAvatarService _avatar;

        private enum Phase : byte { None, SlowingDown, SpeedingUp }

        private Phase _phase;
        private float _rampTime;
        private float _baseSpeed = 1f;

        private Checkpoint _reached;

        private readonly Subject<Checkpoint> _reachedChanged = new();
        private readonly Subject<Checkpoint> _respawned = new();

        /// <summary> The checkpoint a retry would resume from, or null for the level's start. </summary>
        public Checkpoint Reached => _reached;

        /// <summary> Fires when <see cref="Reached"/> becomes a different checkpoint (null included). </summary>
        public IObservable<Checkpoint> ReachedChanged => _reachedChanged;

        // BOTH WAYS BACK TO A CHECKPOINT FIRE THIS, and the asymmetry between them is exactly why
        // it is one event rather than two: the silent rewind keeps the run alive while the button
        // goes through RestartFrom and therefore starts a new one. Both are "the player resumed
        // from a checkpoint", which is the number this feeds; whether it was also a new attempt is
        // a question LevelStarted already answers.

        /// <summary> Fires whenever the run resumes from a checkpoint, by rewind or by button. </summary>
        public IObservable<Checkpoint> Respawned => _respawned;

        /// <summary> Whether a rewind would land anywhere other than the level's start. </summary>
        public bool HasReached => _reached != null;

        /// <summary> Whether the level clock is currently being eased down or back up. </summary>
        public bool IsRespawning => _phase != Phase.None;

        private readonly CompositeDisposable _disposables = new();

        public CheckpointService(GameData gameData, PlayData playData, PlayerService player,
            GameCycleService cycle, GameAvatarService avatar)
        {
            _gameData = gameData;
            _playData = playData;
            _player = player;
            _cycle = cycle;
            _avatar = avatar;

            // A run that begins by any route - a fresh load, the pause menu's Restart, the result
            // window's - must not inherit a ramp the previous one was in the middle of. This is the
            // one place that can tell, since every one of those goes through LevelStarted.
            _player.LevelStarted.Subscribe(_ => CancelRamp()).AddTo(_disposables);
            _player.LevelDisposed.Subscribe(_ => CancelRamp()).AddTo(_disposables);
        }

        public void Dispose()
        {
            CancelRamp();

            _disposables.Dispose();
            _reachedChanged.Dispose();
            _respawned.Dispose();
        }

        public void Tick()
        {
            if (!_playData.levelInitialized) return;

            TrackReached();

            if (_phase == Phase.None) return;

            // A paused level pauses the ramp with it. The alternative - a ramp that runs on while the
            // pause menu is open - lands the respawn behind a window the player is still reading.
            if (!_player.IsStarted || !_playData.playLevel) return;

            _rampTime += Time.deltaTime;
            var t = math.saturate(_rampTime / RampSeconds);

            if (_phase == Phase.SlowingDown)
            {
                _playData.speedModifier = math.lerp(_baseSpeed, 0f, t);
                if (t < 1f) return;

                Respawn();
                _phase = Phase.SpeedingUp;
                _rampTime = 0f;
                return;
            }

            _playData.speedModifier = math.lerp(0f, _baseSpeed, t);
            if (t < 1f) return;

            _playData.speedModifier = _baseSpeed;
            _phase = Phase.None;
        }

        // Called instead of the unconditional PlayerService.Stop() the death used to be wired to -
        // see GameEntryPoint.

        /// <summary> What a lost run does: open the result window, or rewind itself. </summary>
        public void OnDeath()
        {
            if (_gameData.Settings.Interface.OpenMenuOnLose)
            {
                _player.Stop();
                return;
            }

            CaptureBaseSpeed();
            _phase = Phase.SlowingDown;
            _rampTime = 0f;

            BHLogger.Log<CheckpointService>($"Death, rewinding to frame {ResolveRespawnFrame()}");
        }

        // The other entry, and the difference is that the run is already OVER: the result window is
        // up, playback is stopped, and nothing is left to ease down. So this restarts rather than
        // seeks - LevelStopped/LevelStarted have to fire for the avatar to be rebuilt and the life
        // count restored - and only the second half of the ramp is played.

        /// <summary> Restarts the run from the checkpoint it reached. </summary>
        public void RestartFromCheckpoint()
        {
            var checkpoint = _reached;
            var frame = ResolveRespawnFrame();

            CaptureBaseSpeed();
            _player.RestartFrom(frame);

            _cycle.BlockDamage(RampSeconds);
            _avatar.Respawn(checkpoint);

            _playData.speedModifier = 0f;
            _phase = Phase.SpeedingUp;
            _rampTime = 0f;

            _respawned.OnNext(checkpoint);
        }

        // NOT a restart: the run never ended, so LevelStopped must not fire - a screen watching it
        // would put the result window up over a level that is still being played. Everything a
        // restart would have rebuilt is instead restored by hand, and there are exactly three things:
        // the playhead, the life count, and where the avatar stands.
        private void Respawn()
        {
            var frame = ResolveRespawnFrame();

            _player.SeekFrame(frame);
            _cycle.Start();

            // The grace is the ramp-up itself. Without it a checkpoint placed anywhere near live
            // content spends the whole restored life count in the second after the respawn, and the
            // rewind becomes a loop the player cannot get out of.
            _cycle.BlockDamage(RampSeconds);
            _avatar.Respawn(_reached);

            _respawned.OnNext(_reached);
        }

        private int ResolveRespawnFrame()
        {
            if (_reached == null) return FrameRules.MinFrame;
            return CheckpointMath.ResolveFrame(_reached, _player.FrameDuration);
        }

        // Read off PlayData rather than off PlayerInfo.Speed, and only while no ramp is running: a
        // second death inside a ramp must return to the run's own speed, not to whatever the ramp
        // happened to have reached.
        private void CaptureBaseSpeed()
        {
            if (_phase != Phase.None) return;
            _baseSpeed = _playData.speedModifier;
        }

        private void CancelRamp()
        {
            if (_phase == Phase.None) return;

            _playData.speedModifier = _baseSpeed;
            _phase = Phase.None;
            _rampTime = 0f;
        }

        private void TrackReached()
        {
            Checkpoint reached = null;
            if (Enabled && _gameData.ValidLevel)
                CheckpointMath.TryGetReached(_gameData.Level.Game.Events.Checkpoints,
                    _playData.frameLevel, out reached);

            if (ReferenceEquals(reached, _reached)) return;

            _reached = reached;
            _reachedChanged.OnNext(reached);
        }

        // Uninitialized PlayerInfo is the Game screen entered with no launch behind it (a build with
        // no menu); checkpoints are on by default there, exactly as LevelPlayerInfo.Default has them.

        /// <summary> Whether THIS RUN counts checkpoints at all - the launch screen's own toggle. </summary>
        public bool Enabled => !_gameData.PlayerInfo.Initialized
                               || _gameData.PlayerInfo.UseCheckpoints;
    }
}
