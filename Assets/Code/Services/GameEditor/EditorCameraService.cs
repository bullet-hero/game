using BH.GamePlayer;
using BH.Services.Root.Services;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.GameEditor
{
    public class EditorCameraService : ITickable
    {
        private readonly Camera _camera;
        private readonly PlayerService _playerService;
        private readonly LevelPlayer _player;

        public EditorCameraService(Camera camera, PlayerService playerService, LevelPlayer player)
        {
            _camera = camera;
            _playerService = playerService;
            _player = player;
        }

        public void Tick()
        {
            if (_playerService.Data.levelInitialized)
            {
                // TODO change condition for playing in editor
                // _player.LevelFrameState.FrameInstances.CameraTransform.ApplyTo(_camera);
            }
        }
    }
}