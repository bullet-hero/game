using System;
using System.Threading;
using BH.Core;
using BH.Core.Models;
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
        private readonly FontCharacterCache _fontCharacterCache;
        private readonly LevelStateBuilder _levelStateBuilder;
        private readonly ResourceSettings _resourceSettings;
        private readonly IDisposable _capacityLimitSubscription;

        public bool IsInitialized { get; private set; }
        public bool IsStarted { get; private set; }
        public bool AllowInput => IsInitialized && IsStarted && _data.playInframe;
        
        private readonly Subject<Unit> _levelInitialized = new();
        private readonly Subject<Unit> _levelDisposed = new();
        private readonly Subject<Unit> _levelStarted = new();
        private readonly Subject<Unit> _levelStopped = new();
        private readonly Subject<bool> _levelSimulated = new();
        private readonly Subject<PlayData> _levelTimeSimulated = new();
        
        public IObservable<Unit> LevelInitialized => _levelInitialized;
        public IObservable<Unit> LevelDisposed => _levelDisposed;
        public IObservable<Unit> LevelStarted => _levelStarted;
        public IObservable<Unit> LevelStopped => _levelStopped;
        public IObservable<bool> LevelSimulated => _levelSimulated;
        public IObservable<PlayData> LevelTimeSimulated => _levelTimeSimulated;
        
        public PlayerService(GameData gameData, PlayData data, LevelPlayer player, RegistryManager registryManager,
            FontCharacterCache fontCharacterCache, LevelStateBuilder levelStateBuilder,
            ResourceSettings resourceSettings, UserLogger userLogger)
        {
            _gameData = gameData;
            _data = data;
            _player = player;

            _registryManager = registryManager;
            _fontCharacterCache = fontCharacterCache;
            _levelStateBuilder = levelStateBuilder;
            _resourceSettings = resourceSettings;

            // The player itself can't reach UserLogger (it lives one layer above GamePlayer), so the
            // player-facing half of the "this level is too heavy for this device" report is wired here.
            _capacityLimitSubscription = _player.CapacityLimitReached.Subscribe(required =>
                userLogger.Error($"Level needs more objects per frame than this device allows " +
                                 $"({required}) - some of them are not rendered"));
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

            _levelInitialized.Dispose();
            _levelDisposed.Dispose();
            _levelStarted.Dispose();
            _levelStopped.Dispose();
            _levelTimeSimulated.Dispose();
            _levelSimulated.Dispose();
            
            _gameData.LevelState.Dispose();
            _registryManager.UnregisterGameDefined();
        }
        
        public async UniTask InitLevel(CancellationToken token = new())
        {
            if (_data.levelInitialized)
                DisposeLevel();
            
            _gameData.AssertAll();
            
            await _registryManager.LoadUserDefined(_gameData.Level.Resources, _gameData.ResourceContext, token);
            _levelStateBuilder.AddLevel(_gameData.Level, ref _gameData.LevelState);
            _player.TextCharacterCache.UpdateCache();

            EnsureLevelCapacity();

            Apply(_gameData.PlayerInfo);
            ObserveInitialize();
            Restart();
            _data.levelInitialized = true;

            ResetLoopRange();
        }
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
            _fontCharacterCache.Clear();
        }
        public void Tick()
        {
            ProcessTime();

            if (_data.levelInitialized)
            {
                ApplyLoop();
                _levelTimeSimulated.OnNext(_data);
                var frameChanged = ProcessFrame();

                _player.Simulate(ref _gameData.LevelState, PlayerUtils.CreateData(_data, _gameData.PlayerTime, ref _gameData.LevelState));
                _levelSimulated.OnNext(frameChanged);
            }
            else
            {
                _player.Simulate(ref _gameData.LevelState, PlayerUtils.CreateData(_data, _gameData.PlayerTime));
            }
        }
        
        public void Apply(LevelPlayerInfo playerInfo)
        {
            _data.speedModifier = playerInfo.Speed;
        }

        /// <summary>
        /// Preallocates the per-frame buffers for the level being loaded, so playback doesn't have to
        /// grow them (and stutter) on its heaviest frame. The level's own stored hint is only ever a
        /// lower bound - it may be stale, or written by a tool that measured something else - so the
        /// real peak is always measured here as well.
        /// </summary>
        private void EnsureLevelCapacity()
        {
            var measured = FrameCapacities.FromHint(LevelCapacityUtils.GetPeakUsage(_gameData.Level));
            var hinted = FrameCapacities.FromHint(_gameData.Level.Settings.LimitHints);

            // Room on top of the level itself: the reserved camera slot, plus the "inframe" objects
            // the editor and the player avatar create live - those are never part of the level file
            // and are added on top of whatever it holds.
            var inframe = _resourceSettings.InframeCapacity;
            var reserve = new FrameCapacities(FrameIndex.Reserved + inframe, inframe, inframe, inframe, 0);

            _player.EnsureCapacity(FrameCapacities.Max(measured, hinted) + reserve);
        }

        // A stale loop range from a previous GameEditor session must never leak into a fresh
        // level load or into the Editor -> Game round trip (Menu/Game never set these fields
        // themselves) - see PlayData.loopRangeActive.
        private void ResetLoopRange()
        {
            _data.loopRangeActive = false;
            _data.loopWraps = true;
            _data.loopStartFrame = 0;
            _data.loopEndFrame = 0;
        }

        // Editor -> Game round trip fast path (see GameData.IsEditorRoundTrip): the level is
        // already loaded/added into LevelState (EditorService skipped DisposeLevel on the way
        // out) - just apply the chosen player options and (re)start playback instead of a
        // redundant disk reload + registry reload that InitLevel would otherwise do.
        public void ResumeExistingLevel(LevelPlayerInfo playerInfo)
        {
            Apply(playerInfo);
            ResetLoopRange();
            Restart();
        }

        // See LevelPlayer.ClearFrame - forwarded here so callers only need PlayerService.
        public void ClearFrame() => _player.ClearFrame();

        public void Restart()
        {
            Stop();
            _data.timeLevel = 0f;
            Resume();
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
        
        public int FrameLength => _gameData.Level.Settings.FrameLength;
        public int Framerate => _gameData.Level.Settings.Framerate;
        public int SecondsLength => FrameLength / Framerate;
        
        public float GetLevelProgress(int frame) => frame / (float)FrameLength;
        public float GetLevelProgress() => _data.frameLevel / (float)FrameLength;
        public float GetLevelPercent(int frame) => GetLevelProgress(frame) * 100f;
        public float GetLevelPercent() => GetLevelProgress() * 100f;

        // Populated externally (see PlayData.loopRangeActive) - GameEditor's EditorPanelsService is
        // the only current writer, computing either the whole level [0, FrameLength] or, while the
        // Local timeline tab is focused on a single selected object, that object's own
        // [StartFrame, EndFrame]. Without this, playback just ran timeLevel past FrameLength
        // forever with nothing pausing or wrapping it back.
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
                _data.timeLevel = endTime;
                Pause();
            }
        }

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
        }
        
        private bool _forceFrameChanged;
        private bool ProcessFrame()
        {
            var frame = FrameRules.MinFrame;
            if (FrameRules.IsValidTime(_data.timeLevel))
                frame = FrameUtils.ToFrame(_data.timeLevel, Framerate);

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
        }
    }
}