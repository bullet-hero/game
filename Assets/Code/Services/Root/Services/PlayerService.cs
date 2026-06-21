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
        private readonly Camera _camera;
        private readonly GameData _gameData;
        private readonly LevelPlayer _player;
        
        private readonly RegistryManager _registryManager;
        private readonly FontCharacterCache _fontCharacterCache;
        private readonly LevelStateBuilder _levelStateBuilder;

        public PlayData Data { get; }
        public LevelState LevelState;
        public TimeData PlayerTime;
        
        public bool IsInitialized { get; private set; }
        public bool IsStarted { get; private set; }
        public bool AllowInput => IsInitialized && IsStarted && Data.playInframe;
        
        private readonly Subject<Unit> _levelInitialized = new();
        private readonly Subject<Unit> _levelDisposed = new();
        private readonly Subject<Unit> _levelStarted = new();
        private readonly Subject<Unit> _levelStopped = new();
        private readonly Subject<Unit> _levelSimulated = new();
        
        public IObservable<Unit> LevelInitialized => _levelInitialized;
        public IObservable<Unit> LevelDisposed => _levelDisposed;
        public IObservable<Unit> LevelStarted => _levelStarted;
        public IObservable<Unit> LevelStopped => _levelStopped;
        public IObservable<Unit> LevelSimulated => _levelSimulated;
        
        public PlayerService(Camera camera, GameData gameData, PlayData data, LevelPlayer player, 
            RegistryManager registryManager, FontCharacterCache fontCharacterCache, LevelStateBuilder levelStateBuilder)
        {
            _camera = camera;
            _gameData = gameData;
            Data = data;
            _player = player;

            _registryManager = registryManager;
            _fontCharacterCache = fontCharacterCache;
            _levelStateBuilder = levelStateBuilder;
        }

        public void InitGame()
        {
            _registryManager.RegisterGameDefined();
            _levelStateBuilder.Create(ref LevelState);
            
            Data.initialized = true;
        }
        public void DisposeGame()
        {
            Data.initialized = false;
            
            _levelInitialized.Dispose();
            _levelDisposed.Dispose();
            _levelStarted.Dispose();
            _levelStopped.Dispose();
            _levelSimulated.Dispose();
            
            LevelState.Dispose();
            _registryManager.UnregisterGameDefined();
        }
        
        public async UniTask InitLevel(CancellationToken token = new())
        {
            if (Data.levelInitialized)
                DisposeLevel();
            
            _gameData.AssertAll();
            
            await _registryManager.LoadUserDefined(_gameData.Level.Resources, _gameData.ResourceContext, token);
            _levelStateBuilder.AddLevel(_gameData.Level, ref LevelState);
            _player.TextCharacterCache.UpdateCache();
            
            Apply(_gameData.PlayerInfo);
            ObserveInitialize();
            Restart();
            Data.levelInitialized = true;
        }
        public void DisposeLevel()
        {
            Data.levelInitialized = false;
            Exit();
            ObserveStop();
            ObserveDispose();
            
            _player.ClearLevel();
            _levelStateBuilder.RemoveLevel(_gameData.Level, ref LevelState);
            if (_gameData.Level != null)
                _registryManager.UnloadUserDefined(_gameData.Level.Resources);
            _fontCharacterCache.Clear();
        }
        public void Tick()
        {
            if (Data.levelInitialized)
            {
                _player.Simulate(ref LevelState, PlayerUtils.CreateData(Data, PlayerTime, ref LevelState));
                _levelSimulated.OnNext(Unit.Default);

                ProcessTime();
                SetNextFrame();
            }
            else
            {
                _player.Simulate(ref LevelState, PlayerUtils.CreateData(Data, PlayerTime));
                // TODO apply once default camera size to real camera (do when start GameEditor)
                
                ProcessTime();
            }
        }
        
        public void Apply(LevelPlayerInfo playerInfo)
        {
            Data.speedModifier = playerInfo.Speed;
        }
        public void Restart()
        {
            Stop();
            Data.timeLevel = 0f;
            Resume();
        }
        public void Resume()
        {
            ObserveStart();
            Data.playLevel = true;
            Data.playInframe = true;
        }
        public void Pause()
        {
            Data.playLevel = false;
            Data.playInframe = false;
        }
        public void Exit()
        {
            Data.playLevel = false;
            Data.playInframe = true;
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
        private void ObserveSimulate()
        {
            // BHLogger.Log<PlayerService>("LevelSimulated");
            if (!_levelSimulated.HasObservers) return;
            _levelSimulated.OnNext(Unit.Default);
        }
        
        public int FrameLength => _gameData.Level.Settings.FrameLength;
        public int Framerate => _gameData.Level.Settings.Framerate;
        public int SecondsLength => FrameLength / Framerate;
        
        public float GetLevelProgress(int frame) => frame / (float)FrameLength;
        public float GetLevelProgress() => Data.frameLevel / (float)FrameLength;
        public float GetLevelPercent(int frame) => GetLevelProgress(frame) * 100f;
        public float GetLevelPercent() => GetLevelProgress() * 100f;

        private void ProcessTime()
        {
            var deltaTime = Time.deltaTime;
            if (Data.playLevel)
            {
                Data.timeLevel += deltaTime * Data.speedModifier;
            }
            if (Data.playInframe)
            {
                Data.timeInframe += deltaTime;
                PlayerTime = new TimeData(Data.timeInframe, deltaTime);
            }
        }
        private void SetNextFrame()
        {
            var frame = FrameRules.MinFrame;
            
            if (Data.timeLevel >= 0f)
                frame = FrameUtils.ToFrame(Data.timeLevel, Framerate);
            
            if (frame >= FrameLength) // TODO remove from here
            {
                Data.frameLevel = FrameLength;
                Stop();
            }
            else
            {
                Data.frameLevel = frame;
            }
        }
    }
}