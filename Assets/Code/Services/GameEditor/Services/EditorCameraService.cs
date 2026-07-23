using BH.Core.Utils;
using BH.GamePlayer;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Shared.Extensions;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.GameEditor.Services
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
            CameraMath.DefaultCameraTransform.ApplyTo(_camera);
        }
        public void Tick()
        {
            // _player.LevelFrameState.FrameInstances.CameraTransform.ApplyTo(_camera);
            _camera.backgroundColor = _playData.levelInitialized
                ? _player.LevelFrameState.FrameBackground.Value.ToColor() : Color.black;
        }
    }
}