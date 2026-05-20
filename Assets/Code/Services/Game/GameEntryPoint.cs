using System;
using BH.Player;
using BH.Shared.Utils;
using BHSDK.Rules;
using Core;
using Core.Services;
using UnityEngine;
using VContainer.Unity;

namespace Services.Game
{
    public class GameEntryPoint : IStartable, ITickable, IDisposable
    {
        private readonly GameData _gameData;
        private readonly LevelPlayerData _data;
        private readonly Camera _camera;

        private readonly LevelPlayer _player;
        private readonly LevelStateBuilder _levelStateBuilder;
        private readonly RegistryManager _registryManager;
        
        private LevelState _levelState;

        public GameEntryPoint(GameData gameData, LevelPlayerData data, Camera camera,
            LevelPlayer player, LevelStateBuilder levelStateBuilder, RegistryManager registryManager)
        {
            _gameData = gameData;
            _data = data;
            _camera = camera;
            _player = player;
            _levelStateBuilder = levelStateBuilder;
            _registryManager = registryManager;
        }

        public async void Start()
        {
            if (_gameData.Level == null) throw new NullReferenceException($"Level is not selected");
            if (_gameData.LevelMeta == null) throw new NullReferenceException($"LevelMeta is not selected");
            if (_gameData.ResourceContext.Equals(default)) throw new NullReferenceException($"ResourceContext is not valid");
            
            await _registryManager.LoadBuildUserDefined(_gameData.Level, _gameData.ResourceContext);
            _levelStateBuilder.Build(_gameData.Level, ref _levelState);
            _player.Start();
            _data.initialized = true;
        }
        public void Tick()
        {
            if (!_data.initialized) return;
            if (_data.timeCounter >= 0f)
            {
                var data = new LevelPlayer.FrameData(_data.timeCounter, _data.play, _data.speedModifier, ref _levelState.Settings);
                _player.Simulate(ref _levelState, data);
            }
            if (_data.play) _data.timeCounter += Time.deltaTime * _data.speedModifier;
            _data.frameCounter = _data.timeCounter < 0f ? FrameRules.MinFrame
                : FrameUtils.ToFrame(_data.timeCounter, _levelState.Settings.Framerate);
            
            var cameraContext = _player.FrameState.FrameCamera.Value;
            cameraContext.ApplyTo(_camera);
        }
        public void Dispose()
        {
            _data.initialized = false;
            _levelState.Dispose();
        }
    }
}