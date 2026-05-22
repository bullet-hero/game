using System.Threading;
using BH.Player;
using BH.SDK.Rules;
using BH.Services.Game.Utils;
using BH.Services.Shared;
using BH.Shared.Utils;
using Core;
using Core.Services;
using Cysharp.Threading.Tasks;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.Game
{
    public class PlayerController : ITickable
    {
        private readonly Camera _camera;
        private readonly GameData _gameData;
        private readonly LevelPlayerData _data;
        private readonly LevelPlayer _player;
        
        private readonly RegistryManager _registryManager;
        private readonly LevelStateBuilder _levelStateBuilder;

        public LevelState LevelState;

        public PlayerController(Camera camera, GameData gameData, LevelPlayerData data, LevelPlayer player,
            RegistryManager registryManager, LevelStateBuilder levelStateBuilder)
        {
            _camera = camera;
            _gameData = gameData;
            _data = data;
            _player = player;
            
            _registryManager = registryManager;
            _levelStateBuilder = levelStateBuilder;
        }
        
        public async UniTask LoadLevel(CancellationToken token = new())
        {
            _gameData.AssertAll();
            
            await _registryManager.LoadBuildUserDefined(_gameData.Level, _gameData.ResourceContext, token);
            _levelStateBuilder.Build(_gameData.Level, ref LevelState);
            _player.Init();
            
            _data.Apply(_gameData.PlayerInfo);
            _data.Restart();
            _data.initialized = true;
        }
        public void UnloadLevel()
        {
            _data.initialized = false;
            LevelState.Dispose();
        }
        public void Tick()
        {
            if (!_data.initialized) return;
            
            if (_data.timeCounter >= 0f)
                _player.Simulate(ref LevelState, PlayerUtils.CreateData(_data, ref LevelState));
            
            ProcessTime();
            SetNextFrame();
            
            _player.FrameState.FrameCamera.Value.ApplyTo(_camera);
        }
        
        private void Stop()
        {
            Debug.Log($"Stop");
            _data.Pause();
        }

        private void ProcessTime()
        {
            if (_data.play)
                _data.timeCounter += Time.deltaTime * _data.speedModifier;
        }
        private void SetNextFrame()
        {
            var frame = _data.timeCounter < 0f ? FrameRules.MinFrame
                : FrameUtils.ToFrame(_data.timeCounter, LevelState.Settings.Framerate);
            if (frame > _gameData.Level.Settings.FrameLength)
            {
                _data.frameCounter = _gameData.Level.Settings.FrameLength;
                Stop();
            }
            else
            {
                _data.frameCounter = frame;
            }
        }
    }
}