using System;
using System.Threading;
using BH.Core;
using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.Core.Models.Primitives;
using BH.Core.Services;
using BH.GamePlayer;
using BH.GamePlayer.Models;
using BH.SDK.Rules;
using BH.SDK.Utils;
using BH.Services.Root.Models;
using BH.Services.Root.Utils;
using BH.Services.Shared;
using BH.Shared.Logging;
using BH.Shared.Progress;
using BH.Shared.Utils;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.Root.Services
{
    public class PlayerService : ITickable
    {
        private readonly GameData _gameData;
        private readonly PlayData _data;
        private readonly LevelPlayer _player;

        private readonly RegistryManager _registryManager;
        private readonly LevelStateBuilder _levelStateBuilder;
        private readonly ResourceSettings _resourceSettings;
        private readonly ILoadingProgress _loading;
        private readonly IDisposable _capacityLimitSubscription;
        private readonly IDisposable _lowMemorySubscription;

        /// <summary> True while <see cref="InitLevel"/> is assembling the level across frames. </summary>
        private bool _building;

        public bool IsInitialized { get; private set; }
        public bool IsStarted { get; private set; }
        public bool AllowInput => IsInitialized && IsStarted && _data.playInframe;

        private readonly Subject<Unit> _levelInitialized = new();
        private readonly Subject<Unit> _levelDisposed = new();
        private readonly Subject<Unit> _levelStarted = new();
        private readonly Subject<Unit> _levelStopped = new();
        private readonly Subject<bool> _levelSimulated = new();
        private readonly Subject<PlayData> _levelTimeSimulated = new();
        private readonly Subject<Unit> _forceUpdated = new();

        public IObservable<Unit> LevelInitialized => _levelInitialized;
        public IObservable<Unit> LevelDisposed => _levelDisposed;
        public IObservable<Unit> LevelStarted => _levelStarted;
        public IObservable<Unit> LevelStopped => _levelStopped;
        public IObservable<bool> LevelSimulated => _levelSimulated;
        public IObservable<PlayData> LevelTimeSimulated => _levelTimeSimulated;

        // The playhead's CONTENT changed while its number stood still (edit, undo, reseed); every editor
        // mutation routes through ForceUpdate, so Services.Root need not know GameEditor.

        /// <summary> The current frame has to be re-read: its content changed underneath it. </summary>
        public IObservable<Unit> ForceUpdated => _forceUpdated;

        public PlayerService(GameData gameData, PlayData data, LevelPlayer player, RegistryManager registryManager,
            LevelStateBuilder levelStateBuilder, ResourceSettings resourceSettings, UserLogger userLogger,
            ILoadingProgress loading, LowMemoryService lowMemory)
        {
            // The second trim trigger, never the first: a trim under running jobs is unsafe, so it takes
            // the DisposeLevel-safe moment. Docs/Architecture/LEVEL_PLAYBACK.md
            _lowMemorySubscription = lowMemory.Triggered.Subscribe(_ =>
            {
                if (_data.levelInitialized) return;
                _levelStateBuilder.ShrinkLevelState(ref _gameData.LevelState);
            });

            _gameData = gameData;
            _data = data;
            _player = player;

            _registryManager = registryManager;
            _levelStateBuilder = levelStateBuilder;
            _resourceSettings = resourceSettings;
            _loading = loading;

            // The player itself can't reach UserLogger (it lives one layer above GamePlayer), so the
            // player-facing half of the "this level is too heavy for this device" report is wired here.
            _capacityLimitSubscription = _player.CapacityLimitReached.Subscribe(required =>
                userLogger.ErrorKey("root_player_capacity-limit", required));
        }

        public void InitGame()
        {
            _registryManager.RegisterGameDefined();
            _levelStateBuilder.Create(ref _gameData.LevelState);

            _data.initialized = true;
        }

        public void DisposeGame()
        {
            _data.initialized = false;

            _capacityLimitSubscription.Dispose();
            _lowMemorySubscription.Dispose();

            _levelInitialized.Dispose();
            _levelDisposed.Dispose();
            _levelStarted.Dispose();
            _levelStopped.Dispose();
            _levelTimeSimulated.Dispose();
            _levelSimulated.Dispose();
            _forceUpdated.Dispose();

            _gameData.LevelState.Dispose();
            _registryManager.UnregisterGameDefined();
        }

        // The two stages are reported HERE, not by callers: Building must be up while the build runs.
        // Docs/Architecture/LEVEL_PLAYBACK.md

        public async UniTask InitLevel(CancellationToken token = new())
        {
            if (_data.levelInitialized)
                DisposeLevel();

            _gameData.AssertAll();

            // Cancelling here must leave LevelState untouched and undo the images and audio that already
            // arrived (the registry is app-wide).
            _loading.Report(LoadingStage.Resources);
            try
            {
                await _registryManager.LoadUserDefined(_gameData.Level.Resources,
                    _gameData.ResourceContext, token);
            }
            catch (OperationCanceledException)
            {
                _registryManager.UnloadUserDefined(_gameData.Level.Resources);
                throw;
            }

            _loading.Report(LoadingStage.Building);

            // The one place that knows both numbers; trims only here, before the build (a trim renumbers,
            // safe only while nothing is added). Docs/Architecture/LEVEL_PLAYBACK.md
            _levelStateBuilder.ShrinkLevelState(ref _gameData.LevelState, _gameData.Level.Game.Objects.Count);

            // Highest tier of seed resolution - the launch screen's own field, if the player filled
            // one in. PlayerInfo may be uninitialized here (a level opened straight into the editor
            // never went through a launch screen), which reads as 0 and defers to the level.
            var seedOverride = _gameData.PlayerInfo.Initialized ? _gameData.PlayerInfo.Seed : LevelRules.NullSeed;
            await BuildLevelAsync(seedOverride, token);
            _player.TextCharacterCache.UpdateCache(_gameData.Level.Hints);

            EnsureLevelCapacity();

            Apply(_gameData.PlayerInfo);

            // Raised BEFORE the event that announces it: subscribers guard on levelInitialized.
            // Restart stays after, so LevelInitialized precedes LevelStarted.
            _data.levelInitialized = true;
            ObserveInitialize();
            Restart();

            ResetLoopRange();
        }

        // One object per frame, here, because a ref LevelState cannot cross an await. A cancelled build
        // is finished before it is undone (RemoveLevel walks only what was added). LEVEL_PLAYBACK.md

        /// <summary> Builds the level into <see cref="GameData.LevelState"/> across frames. </summary>
        private async UniTask BuildLevelAsync(int seedOverride, CancellationToken token)
        {
            var job = _levelStateBuilder.BeginAddLevel(_gameData.Level, ref _gameData.LevelState, seedOverride);

            _building = true;
            try
            {
                while (_levelStateBuilder.StepAddLevel(job, ref _gameData.LevelState, BuildBudgetMs))
                {
                    _loading.ReportProgress(job.Progress);

                    token.ThrowIfCancellationRequested();
                    await UniTask.Yield(PlayerLoopTiming.Update);
                }
            }
            catch (OperationCanceledException)
            {
                while (_levelStateBuilder.StepAddLevel(job, ref _gameData.LevelState, LevelStateBuilder.NoBudget))
                {
                }

                _levelStateBuilder.RemoveLevel(_gameData.Level, ref _gameData.LevelState);
                _registryManager.UnloadUserDefined(_gameData.Level.Resources);
                throw;
            }
            finally
            {
                _building = false;
            }
        }

        // The bake's own slice, and for the same reason: long enough that the per-frame overhead is
        // noise against it, short enough that the frame it runs in still draws.
        private const double BuildBudgetMs = 8d;

        public void DisposeLevel()
        {
            _data.levelInitialized = false;
            Exit();
            ObserveStop();
            ObserveDispose();

            _player.ClearLevel();
            _player.ResetCapacity();
            _levelStateBuilder.RemoveLevel(_gameData.Level, ref _gameData.LevelState);
            if (_gameData.Level != null)
                _registryManager.UnloadUserDefined(_gameData.Level.Resources);

            // RemoveLevel drops each text object's entry as it goes; this catches anything an
            // inframe object left behind, so a text id can never carry into the next level.
            _gameData.LevelState.Texts.Clear();

            // Not trimmed here on purpose: close-then-open would grow the buffers straight back.
            // The decision is InitLevel's (LevelStateShrinkPolicy).
        }

        public void Tick()
        {
            // Nothing is simulated before InitGame: LevelState is unallocated for at least one frame
            // after the container is built (and again after a Play-mode domain reload).
            // Both branches below call Simulate. Docs/Architecture/LEVEL_PLAYBACK.md
            if (!_data.initialized) return;

            // Nothing is simulated while building: the state holds half a level with ungrown buffers.
            if (_building) return;

            ProcessTime();

            if (_data.levelInitialized)
            {
                ApplyLoop();
                _levelTimeSimulated.OnNext(_data);
                var frameChanged = ProcessFrame();

                _player.Simulate(ref _gameData.LevelState,
                    PlayerUtils.CreateData(_data, _gameData.PlayerTime, ref _gameData.LevelState));
                _levelSimulated.OnNext(frameChanged);
            }
            else
            {
                _player.Simulate(ref _gameData.LevelState, PlayerUtils.CreateData(_data, _gameData.PlayerTime));
            }
        }

        // Clamped here rather than trusted: PlayerInfo.Speed comes from a launch screen's slider,
        // and speedModifier feeds both the level clock and every AudioSource's pitch.
        public void Apply(LevelPlayerInfo playerInfo)
        {
            _data.speedModifier = FrameUtils.ClampSpeed(playerInfo.Speed);
        }

        /// <summary>
        /// Preallocates the per-frame buffers for the level being loaded. The level's stored hint is only
        /// a lower bound, so the real peak is always measured here as well.
        /// </summary>
        private void EnsureLevelCapacity()
        {
            // Measured with the renderer's own verdicts (shaders resolved), or Auto objects count as
            // transparent and the opaque pool is undersized.
            var shaders = _gameData.LevelState.ShapeInstances.Shaders;
            var measured = FrameCapacities.FromHint(LevelCapacityUtils.GetPeakUsage(_gameData.Level,
                shape => shaders.TryGetValue(shape.ObjectId, out var opaque) && opaque));
            var hinted = FrameCapacities.FromHint(_gameData.Level.Hints?.Limits);

            // Room on top of the level itself: the reserved camera slot, plus the "inframe" objects
            // the editor and the player avatar create live - those are never part of the level file
            // and are added on top of whatever it holds.
            var inframe = _resourceSettings.InframeCapacity;
            // The whole inframe reserve is TRANSPARENT: every inframe object is an alpha overlay.
            // Effects and texts take their own smaller numbers (ResourceSettings).
            var reserve = new FrameCapacities(FrameIndex.Reserved + inframe, 0, inframe,
                _resourceSettings.InframeEffectsCapacity, _resourceSettings.InframeTextsCapacity, 0);

            _player.EnsureCapacity(FrameCapacities.Max(measured, hinted) + reserve);
        }

        // A stale loop range from a previous GameEditor session must never leak into a fresh
        // level load or into the Editor -> Game round trip (Menu/Game never set these fields
        // themselves) - see PlayData.loopRangeActive.
        private void ResetLoopRange()
        {
            _data.loopRangeActive = false;
            _data.loopWraps = true;
            _data.loopStartFrame = FrameRules.NoFrame;
            _data.loopEndFrame = FrameRules.NoFrame;
        }

        // Editor -> Game round trip fast path (GameData.IsEditorRoundTrip): the level is already in
        // LevelState, so only apply the player options and restart.
        public void ResumeExistingLevel(LevelPlayerInfo playerInfo)
        {
            // LevelState carries the seed the editor session resolved, not this launch's: re-resolve.
            _gameData.LevelState.Settings.Seed =
                SettingsGroup.ResolveSeed(playerInfo.Seed, _gameData.Level.Settings.Seed);

            Apply(playerInfo);
            ResetLoopRange();
            Restart();
        }

        // The return leg: PlayData and the lifecycle flags survive the scope swap but InitLevel is skipped.
        // Invariant: playInframe is true in every scope not mid-teardown; Exit() restores it, Stop()
        // does not. Docs/Architecture/LEVEL_PLAYBACK.md

        /// <summary> Hands a level already in LevelState back to an EDITOR session, paused, with the
        /// playhead and speed the author left - see <see cref="ResumeExistingLevel"/>. </summary>
        public void ResumeEditingExistingLevel(EditorPlaybackHandoff handoff)
        {
            handoff.Resolve(out var timeLevel, out var speedModifier);
            _data.timeLevel = timeLevel;
            _data.speedModifier = speedModifier;
            ResetLoopRange();

            // Not Restart (that replays from frame one, which is not what returning from a test run
            // means) and not Resume (the editor comes back paused). The seed is left alone too - it
            // is playback state the editor's own reseed button owns, and the level is unchanged.
            _data.playLevel = false;
            _data.playInframe = true;

            // What raises IsStarted and fires LevelStarted - the event EditorAvatarService needs to
            // create the preview player at all, and which fired last in the scope that is now gone.
            // Guarded by IsStarted, so a session that somehow already started sees a no-op.
            ObserveStart();
            ForceUpdate();
        }

        // Ignores both authored tiers on purpose ("roll another one"); playback state, not undoable.

        /// <summary> Rolls a fresh runtime seed for the loaded level and re-renders the frame. </summary>
        public uint RegenerateSeed()
        {
            var seed = SettingsGroup.GenerateSeed();
            LevelRules.AssertSeed(seed);

            _gameData.LevelState.Settings.Seed = unchecked((uint)seed);
            ForceUpdate();
            return _gameData.LevelState.Settings.Seed;
        }

        /// <summary> Seed playback is currently running on - never zero once a level is loaded. </summary>
        public uint CurrentSeed => _gameData.LevelState.Initialized ? _gameData.LevelState.Settings.Seed : 0u;

        /// <summary> Re-resolves the seed with <paramref name="seed"/> as the highest-priority override,
        /// exactly as <see cref="ResumeExistingLevel"/> does for a launch - the level's own seed when
        /// this is <see cref="LevelRules.NullSeed"/>, a fresh one when neither is set. </summary>
        public uint ApplySeed(int seed)
        {
            if (!_gameData.LevelState.Initialized || _gameData.Level == null) return 0u;

            _gameData.LevelState.Settings.Seed = SettingsGroup.ResolveSeed(seed, _gameData.Level.Settings.Seed);
            ForceUpdate();
            return _gameData.LevelState.Settings.Seed;
        }

        /// <summary> Puts back a seed read earlier from <see cref="CurrentSeed"/>, untouched by any
        /// resolution - what the video export restores when it ends. </summary>
        public void RestoreSeed(uint seed)
        {
            if (!_gameData.LevelState.Initialized || seed == 0u) return;

            _gameData.LevelState.Settings.Seed = seed;
            ForceUpdate();
        }

        // See LevelPlayer.ClearFrame - forwarded here so callers only need PlayerService.
        public void ClearFrame() => _player.ClearFrame();

        public void Restart()
        {
            Stop();
            _data.timeLevel = 0f;
            Resume();
        }

        // RestartFrom goes through Stop/Resume (the run ended); SeekFrame moves a live run's playhead.

        /// <summary> Restarts playback from <paramref name="frame"/> instead of the level's start. </summary>
        public void RestartFrom(int frame)
        {
            Stop();
            _data.SetFrame(frame, Framerate);
            Resume();
        }

        /// <summary> Moves the playhead of a RUNNING level, leaving the run itself alone. </summary>
        public void SeekFrame(int frame)
        {
            _data.SetFrame(frame, Framerate);
            ForceUpdate();
        }

        public void Resume()
        {
            ObserveStart();
            _data.playLevel = true;
            _data.playInframe = true;
        }

        public void Pause()
        {
            _data.playLevel = false;
            _data.playInframe = false;
        }

        public void Exit()
        {
            _data.playLevel = false;
            _data.playInframe = true;
        }

        public void Stop()
        {
            Pause();
            ObserveStop();
        }

        private void ObserveInitialize()
        {
            if (IsInitialized) return;
            BHLogger.Log<PlayerService>("LevelInitialized");
            IsInitialized = true;
            if (!_levelInitialized.HasObservers) return;
            _levelInitialized.OnNext(Unit.Default);
        }

        private void ObserveDispose()
        {
            if (!IsInitialized) return;
            BHLogger.Log<PlayerService>("LevelDisposed");
            IsInitialized = false;
            if (!_levelDisposed.HasObservers) return;
            _levelDisposed.OnNext(Unit.Default);
        }

        private void ObserveStart()
        {
            if (IsStarted) return;
            BHLogger.Log<PlayerService>("LevelStarted");
            IsStarted = true;
            if (!_levelStarted.HasObservers) return;
            _levelStarted.OnNext(Unit.Default);
        }

        private void ObserveStop()
        {
            if (!IsStarted) return;
            BHLogger.Log<PlayerService>("LevelStopped");
            IsStarted = false;
            if (!_levelStopped.HasObservers) return;
            _levelStopped.OnNext(Unit.Default);
        }

        public int FrameDuration => _gameData.Level.Settings.FrameDuration;
        public int Framerate => _gameData.Level.Settings.Fps;

        // FrameDuration is a COUNT: use the count conversion, not ToTime (a position, one frame short).

        /// <summary> Level length in seconds, i.e. the time of its end boundary. </summary>
        public float SecondsDuration => FrameUtils.ToSecondsCount(FrameDuration, Framerate);

        // From the first frame over the span to the LAST frame, so the end reads 1. Both halves: FrameRules.
        public float GetLevelProgress(int frame) => FrameRules.ProgressOf(frame, FrameDuration);
        public float GetLevelProgress() => GetLevelProgress(_data.frameLevel);
        public float GetLevelPercent(int frame) => GetLevelProgress(frame) * 100f;
        public float GetLevelPercent() => GetLevelProgress() * 100f;

        /// <summary> Time of the frame a seek bar at <paramref name="progress"/> addresses - never the
        /// end boundary, which plays nothing. </summary>
        public float GetTimeAtProgress(float progress) =>
            FrameUtils.ToTime(FrameRules.FrameAtProgress(progress, FrameDuration), Framerate);

        // Populated externally (PlayData.loopRangeActive); EditorPanelsService is the only writer.
        private void ApplyLoop()
        {
            if (!_data.loopRangeActive || !_data.playLevel) return;
            if (_data.loopEndFrame <= _data.loopStartFrame) return;

            var endTime = FrameUtils.ToTime(_data.loopEndFrame, Framerate);
            if (_data.timeLevel < endTime) return;

            if (_data.loopWraps)
            {
                var startTime = FrameUtils.ToTime(_data.loopStartFrame, Framerate);
                var range = endTime - startTime;
                _data.timeLevel = startTime + (_data.timeLevel - startTime) % range;
            }
            else
            {
                // Parked on the last FRAME: loopEndFrame is an exclusive boundary, one past the last cell.
                _data.timeLevel = FrameUtils.ToTime(_data.loopEndFrame - 1, Framerate);
                Pause();
            }
        }

        // A stopped clock reports a ZERO delta, written every frame (a snapshot, not an event): a stale
        // delta kept knockback and dash moving under the pause menu. Docs/Architecture/LEVEL_PLAYBACK.md

        private void ProcessTime()
        {
            var deltaTime = Time.deltaTime;
            if (_data.playLevel)
            {
                _data.timeLevel += deltaTime * _data.speedModifier;
            }

            if (_data.playInframe)
            {
                _data.timeInframe += deltaTime;
                _gameData.PlayerTime = new TimeData(_data.timeInframe, deltaTime);
            }
            else
            {
                _gameData.PlayerTime = new TimeData(_data.timeInframe, 0f);
            }
        }

        // Clamped to the last cell here, the one place time becomes a frame number: timeLevel may run
        // past the end boundary, which has no cell.

        private bool _forceFrameChanged;

        private bool ProcessFrame()
        {
            var frame = FrameRules.MinFrame;
            if (FrameRules.IsValidTime(_data.timeLevel))
                frame = FrameUtils.ToFrame(_data.timeLevel, Framerate);

            var lastFrame = FrameRules.LastFrameOf(FrameDuration);
            if (lastFrame < FrameRules.MinFrame) lastFrame = FrameRules.MinFrame;
            if (frame > lastFrame) frame = lastFrame;

            var lastFrameLevel = _data.frameLevel;
            _data.frameLevel = frame;

            if (_forceFrameChanged)
            {
                _forceFrameChanged = false;
                return true;
            }

            return lastFrameLevel != _data.frameLevel;
        }

        public void ForceUpdate()
        {
            _forceFrameChanged = true;
            _player.ForceRefreshEffects();
            _forceUpdated.OnNext(Unit.Default);
        }
    }
}