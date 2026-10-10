using System;
using BH.Core.Models;
using BH.Core.Utils;
using BH.SDK.Models.Events;
using BH.SDK.Rules;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Shared.Logging;
using UniRx;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.Game.Services
{
    // The one place that decides what a checkpoint does. The reached checkpoint is DERIVED from the
    // playhead, never accumulated; the ramp is PlayData.speedModifier and nothing in the simulation changes.
    // see TrackReached. TODO post-alpha: reviving dead allies is the second grant the model reserves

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

        // The ramp itself is Core's CheckpointRamp - a pure value, so the one piece of arithmetic
        // in this feature is exercised in EditMode rather than only by the bot corpus.
        private CheckpointRamp _ramp;

        private Checkpoint _reached;

        private readonly Subject<Checkpoint> _reachedChanged = new();
        private readonly Subject<Checkpoint> _respawned = new();

        /// <summary> The checkpoint a retry would resume from, or null for the level's start. </summary>
        public Checkpoint Reached => _reached;

        /// <summary> Fires when <see cref="Reached"/> becomes a different checkpoint (null included). </summary>
        public IObservable<Checkpoint> ReachedChanged => _reachedChanged;

        // Both ways back (silent rewind, button) fire this one event: it feeds "resumed from a checkpoint";
        // whether it was also a new attempt is what LevelStarted answers.

        /// <summary> Fires whenever the run resumes from a checkpoint, by rewind or by button. </summary>
        public IObservable<Checkpoint> Respawned => _respawned;

        /// <summary> Whether a rewind would land anywhere other than the level's start. </summary>
        public bool HasReached => _reached != null;

        /// <summary> Whether the level clock is currently being eased down or back up. </summary>
        public bool IsRespawning => _ramp.IsRunning;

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

            if (!_ramp.IsRunning) return;

            // A paused level pauses the ramp with it. The alternative - a ramp that runs on while the
            // pause menu is open - lands the respawn behind a window the player is still reading.
            if (!_player.IsStarted || !_playData.playLevel) return;

            if (!_ramp.Step(Time.deltaTime, RampSeconds, out var speedModifier, out var respawn)) return;

            // Written BEFORE the seek, exactly as it was: the respawn happens on a stopped clock.
            _playData.speedModifier = speedModifier;
            if (respawn) Respawn();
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

            _ramp.BeginSlowdown(_playData.speedModifier);

            BHLogger.Log<CheckpointService>($"Death, rewinding to frame {ResolveRespawnFrame()}");
        }

        // The run is already OVER here (result window up): restart instead of seeking, and play only the
        // second half of the ramp. The restart MUST come first: RestartFrom raises LevelStarted, which
        // cancels a ramp in flight, and `speedModifier = 0f` would then park the clock at zero.

        /// <summary> Restarts the run from the checkpoint it reached. </summary>
        public void RestartFromCheckpoint()
        {
            var checkpoint = _reached;
            var frame = ResolveRespawnFrame();

            _player.RestartFrom(frame);
            _ramp.BeginSpeedUp(_playData.speedModifier);

            _cycle.BlockDamage(RampSeconds);
            _avatar.Respawn(checkpoint);

            _playData.speedModifier = 0f;

            _respawned.OnNext(checkpoint);
        }

        // Not a restart: LevelStopped must not fire (a screen would put the result window over a live
        // level), so the playhead, the life count and the avatar position are restored by hand.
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

        // The base speed is read off PlayData rather than off PlayerInfo.Speed, and the ramp keeps
        // the first one it was given for the whole sequence - see CheckpointRamp's own header.

        private void CancelRamp()
        {
            if (_ramp.Cancel(out var speedModifier))
                _playData.speedModifier = speedModifier;
        }

        private void TrackReached()
        {
            Checkpoint reached = null;
            if (Enabled && _gameData.ValidLevel)
                CheckpointMath.TryGetReached(_gameData.Level.Game.Events.Checkpoints,
                    _playData.frameLevel, out reached);

            if (ReferenceEquals(reached, _reached)) return;

            _reached = reached;

            // The heal rides the transition, not the frame: it fires once when the reached checkpoint
            // becomes a different one, and before the event so ReachedChanged listeners see the new count.
            if (reached is { RestoreHealth: true }) _cycle.RestoreLives();

            _reachedChanged.OnNext(reached);
        }

        // Uninitialized PlayerInfo is the Game screen entered with no launch behind it (a build with
        // no menu); checkpoints are on by default there, exactly as LevelPlayerInfo.Default has them.

        /// <summary> Whether THIS RUN counts checkpoints at all - the launch screen's own toggle. </summary>
        public bool Enabled => !_gameData.PlayerInfo.Initialized
                               || _gameData.PlayerInfo.UseCheckpoints;
    }
}
