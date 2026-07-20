using BH.GamePlayer;
using BH.Services.Root.Models;
using BH.Shared.Extensions;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.Game.Services
{
    public class GameCameraService : ITickable
    {
        private readonly Camera _camera;
        private readonly PlayData _playData;
        private readonly LevelPlayer _player;

        public GameCameraService(Camera camera, PlayData playData, LevelPlayer player)
        {
            _camera = camera;
            _playData = playData;
            _player = player;
        }

        public void Tick()
        {
            if (_playData.levelInitialized)
            {
                _player.LevelFrameState.FrameInstances.CameraTransform.ApplyTo(_camera);
                _camera.backgroundColor = _player.LevelFrameState.FrameBackground.Value.ToColor();
            }
            // else _camera.backgroundColor = Color.black;
        }
    }
}