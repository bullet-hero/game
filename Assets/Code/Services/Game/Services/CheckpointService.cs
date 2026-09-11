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
    // A CHECKPOINT ALSO GRANTS, and that half is authored per checkpoint rather than decided here:
    // Checkpoint.RestoreHealth refills the run's lives the moment the playhead crosses it. It is a
    // MID-RUN heal and nothing to do with the respawn, which refills unconditionally either way -
    // see TrackReached. TODO post-alpha: reviving dead allies is the second grant the model reserves
    // room for; there are no allies yet, so neither the key nor the branch exists.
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

        // The other entry, and the difference is that the run is already OVER: the result window is
        // up, playback is stopped, and nothing is left to ease down. So this restarts rather than
        // seeks - LevelStopped/LevelStarted have to fire for the avatar to be rebuilt and the life
        // count restored - and only the second half of the ramp is played.
        //
        // THE RESTART COMES FIRST, AND THE ORDER IS THE WHOLE CORRECTNESS OF THIS METHOD. RestartFrom
        // raises LevelStarted, and THIS SERVICE subscribes to it to cancel a ramp left over from the
        // previous run - so a ramp begun before that call is cancelled by the call itself, and the
        // `speedModifier = 0f` below then parks the level clock at zero with nothing running to bring
        // it back. The failure is silent and reads as a hung level that still takes input: the level
        // clock is the only thing multiplied by speedModifier, while the inframe clock the avatar
        // moves on is not, so the player walks around a frozen level with no error anywhere.
        // Beginning the ramp AFTER the restart also captures the right base speed either way - the
        // cancel has just restored it if a rewind was in flight, and left the run's own speed alone
        // if it was not.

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

            // THE HEAL RIDES ON THE TRANSITION, not on the frame: this method only gets past the
            // line above when the reached checkpoint actually BECOMES a different one, so crossing
            // an authored checkpoint refills once rather than every frame spent past it. Scrubbing
            // back and forward over the same checkpoint heals again, which is the same thing
            // playing the section again does and is what an author would expect.
            //
            // Before the event rather than after, so anything listening to ReachedChanged already
            // sees the restored count.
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
