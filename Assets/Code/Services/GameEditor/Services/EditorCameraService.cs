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
        private readonly CameraColorService _cameraColor;
        private readonly PlayData _playData;
        private readonly LevelPlayer _player;

        public EditorCameraService(Camera camera, CameraColorService cameraColor, PlayData playData, LevelPlayer player)
        {
            _camera = camera;
            _cameraColor = cameraColor;
            _playData = playData;
            _player = player;
        }

        public void Start()
        {
            CameraMath.DefaultCameraTransform.ApplyTo(_camera);
        }
        public void Tick()
        {
            if (!_playData.levelInitialized)
            {
                _cameraColor.SetDefault();
                return;
            }

            // levelInitialized does not mean the native frame state is alive: Play-mode exit destroys scopes
            // in an undefined order, so a tick can land after the buffers are gone (same guard as
            // BaseInframeService).
            if (!_player.LevelFrameState.Initialized) return;

            var color = _player.LevelFrameState.FrameBackground.Value.ToColor();
            _cameraColor.Set(color);
        }
    }
}