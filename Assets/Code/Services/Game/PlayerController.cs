using System;
using System.Collections.Generic;
using System.Threading;
using BH.Core;
using BH.Core.Services;
using BH.Player;
using BH.Player.Models;
using BH.SDK.Rules;
using BH.Services.Game.Inframes;
using BH.Services.Game.Models;
using BH.Services.Game.Utils;
using BH.Services.Shared;
using BH.Shared.Logging;
using BH.Shared.Utils;
using Cysharp.Threading.Tasks;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.Game
{
    public class PlayerController : ITickable
    {
        private readonly Camera _camera;
        private readonly GameData _gameData;
        private readonly LevelPlayer _player;
        
        private readonly IReadOnlyList<IInframeService> _inframeServices;
        private readonly RegistryManager _registryManager;
        private readonly FontCharacterCache _fontCharacterCache;
        private readonly LevelStateBuilder _levelStateBuilder;

        public PlayData Data { get; }
        public LevelState LevelState;
        
        private bool _levelStarted;
        public event Action OnLevelLoaded;
        public event Action OnLevelUnloaded;
        public event Action OnLevelStarted;
        public event Action OnLevelStopped;
        
        public PlayerController(Camera camera, GameData gameData, PlayData data, LevelPlayer player, 
            IReadOnlyList<IInframeService> inframeServices, RegistryManager registryManager,
            FontCharacterCache fontCharacterCache, LevelStateBuilder levelStateBuilder)
        {
            _camera = camera;
            _gameData = gameData;
            Data = data;
            _player = player;
            _inframeServices = inframeServices;

            _registryManager = registryManager;
            _fontCharacterCache = fontCharacterCache;
            _levelStateBuilder = levelStateBuilder;
        }
        
        public async UniTask LoadLevel(CancellationToken token = new())
        {
            _gameData.AssertAll();
            
            await _registryManager.LoadBuildUserDefined(_gameData.Level, _gameData.ResourceContext, token);
            _levelStateBuilder.Build(_gameData.Level, ref LevelState);
            foreach (var inframeService in _inframeServices)
                inframeService.Create(ref LevelState);
            _player.Init();
            
            Apply(_gameData.PlayerInfo);
            LevelLoaded();
            Restart();
            Data.initialized = true;
        }
        public void UnloadLevel()
        {
            Data.initialized = false;
            LevelUnloaded();
            
            foreach (var inframeService in _inframeServices)
                inframeService.Destroy(ref LevelState);
            
            LevelState.Dispose();
            _registryManager.Clear();
            _fontCharacterCache.Clear();
        }
        public void Tick()
        {
            if (!Data.initialized) return;
            
            foreach (var inframeService in _inframeServices)
                inframeService.Update(ref LevelState, ref _player.LevelFrameState);
            
            if (Data.timeCounter >= 0f)
                _player.Simulate(ref LevelState, PlayerUtils.CreateData(Data, ref LevelState));
            
            ProcessTime();
            SetNextFrame();
            
            _player.LevelFrameState.FrameCamera.Value.ApplyTo(_camera);
        }
        
        public void Apply(LevelPlayerInfo playerInfo)
        {
            Data.speedModifier = playerInfo.Speed;
        }
        public void Restart()
        {
            Data.timeCounter = 0f;
            Resume();
        }
        public void Resume()
        {
            if (!_levelStarted)
                LevelStarted();
            Data.play = true;
        }
        public void Pause()
        {
            Data.play = false;
        }
        
        private void Stop()
        {
            if (!Data.play) return;
            Data.play = false;
            
            Pause();
            LevelStopped();
        }

        private void LevelLoaded()
        {
            BHLogger.Log<PlayerController>("OnLevelLoaded");
            OnLevelLoaded?.Invoke();
        }
        private void LevelUnloaded()
        {
            BHLogger.Log<PlayerController>("OnLevelUnloaded");
            OnLevelUnloaded?.Invoke();
        }
        private void LevelStarted()
        {
            BHLogger.Log<PlayerController>("OnLevelStarted");
            _levelStarted = true;
            OnLevelStarted?.Invoke();
        }
        private void LevelStopped()
        {
            BHLogger.Log<PlayerController>("OnLevelStopped");
            _levelStarted = false;
            OnLevelStopped?.Invoke();
        }
        
        public int FrameLength => _gameData.Level.Settings.FrameLength;
        public float GetLevelProgress(int frame) => frame / (float)FrameLength;
        public float GetLevelProgress() => Data.frameCounter / (float)FrameLength;
        public float GetLevelPercent(int frame) => GetLevelProgress(frame) * 100f;
        public float GetLevelPercent() => GetLevelProgress() * 100f;

        private void ProcessTime()
        {
            if (Data.play)
                Data.timeCounter += Time.deltaTime * Data.speedModifier;
        }
        private void SetNextFrame()
        {
            var frame = FrameRules.MinFrame;
            
            if (Data.timeCounter >= 0f)
                frame = FrameUtils.ToFrame(Data.timeCounter, LevelState.Settings.Framerate);
            
            if (frame >= FrameLength)
            {
                Data.frameCounter = FrameLength;
                Stop();
            }
            else
            {
                Data.frameCounter = frame;
            }
        }
    }
}