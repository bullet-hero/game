using System;
using System.Threading;
using BH.Core;
using BH.Core.Models;
using BH.Core.Services;
using BH.GamePlayer;
using BH.GamePlayer.Models;
using BH.SDK.Rules;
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

        public TimeData PlayerTime;
        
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
            FontCharacterCache fontCharacterCache, LevelStateBuilder levelStateBuilder)
        {
            _gameData = gameData;
            _data = data;
            _player = player;

            _registryManager = registryManager;
            _fontCharacterCache = fontCharacterCache;
            _levelStateBuilder = levelStateBuilder;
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
            
            Apply(_gameData.PlayerInfo);
            ObserveInitialize();
            Restart();
            _data.levelInitialized = true;
        }
        public void DisposeLevel()
        {
            _data.levelInitialized = false;
            Exit();
            ObserveStop();
            ObserveDispose();
            
            _player.ClearLevel();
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
                _levelTimeSimulated.OnNext(_data);
                var frameChanged = ProcessFrame();
                
                _player.Simulate(ref _gameData.LevelState, PlayerUtils.CreateData(_data, PlayerTime, ref _gameData.LevelState));
                _levelSimulated.OnNext(frameChanged);
            }
            else
            {
                _player.Simulate(ref _gameData.LevelState, PlayerUtils.CreateData(_data, PlayerTime));
            }
        }
        
        public void Apply(LevelPlayerInfo playerInfo)
        {
            _data.speedModifier = playerInfo.Speed;
        }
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
                PlayerTime = new TimeData(_data.timeInframe, deltaTime);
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
        }
    }
}