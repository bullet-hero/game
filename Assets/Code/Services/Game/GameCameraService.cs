using BH.GamePlayer;
using BH.Services.Root.Services;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.Game
{
    public class GameCameraService : ITickable
    {
        private readonly Camera _camera;
        private readonly PlayerService _playerService;
        private readonly LevelPlayer _player;

        public GameCameraService(Camera camera, PlayerService playerService, LevelPlayer player)
        {
            _camera = camera;
            _playerService = playerService;
            _player = player;
        }

        public void Tick()
        {
            if (_playerService.Data.levelInitialized)
            {
                _player.LevelFrameState.FrameInstances.CameraTransform.ApplyTo(_camera);
            }
        }
    }
}