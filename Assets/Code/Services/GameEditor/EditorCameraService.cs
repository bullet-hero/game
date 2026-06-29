using BH.GamePlayer;
using BH.Services.Root;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.GameEditor
{
    public class EditorCameraService : IStartable, ITickable
    {
        private readonly Camera _camera;
        private readonly PlayerService _playerService;
        private readonly PlayData _playData;
        private readonly LevelPlayerSettings _playerSettings;
        private readonly LevelPlayer _player;

        public EditorCameraService(Camera camera, PlayerService playerService, PlayData playData,
            LevelPlayerSettings playerSettings, LevelPlayer player)
        {
            _camera = camera;
            _playerService = playerService;
            _playData = playData;
            _playerSettings = playerSettings;
            _player = player;
        }

        public void Start()
        {
            _playerSettings.DefaultCameraTransform.ApplyTo(_camera);
        }
        public void Tick()
        {
            if (_playData.levelInitialized)
            {
                // TODO change condition for playing in editor
                // _player.LevelFrameState.FrameInstances.CameraTransform.ApplyTo(_camera);
            }
        }
    }
}