using System;
using BH.Core.Utils;
using BH.GamePlayer;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Shared.Extensions;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.Game.Services
{
    public class GameCameraService : ITickable, IDisposable
    {
        private readonly Camera _camera;
        private readonly CameraColorService _cameraColor;
        private readonly PlayData _playData;
        private readonly LevelPlayer _player;

        public GameCameraService(Camera camera, CameraColorService cameraColor, PlayData playData, LevelPlayer player)
        {
            _camera = camera;
            _cameraColor = cameraColor;
            _playData = playData;
            _player = player;
        }

        public void Tick()
        {
            if (!_playData.levelInitialized)
            {
                _cameraColor.SetDefault();
                return;
            }

            // levelInitialized says the level is loaded, not that the player's native frame state is
            // still alive: Play-mode exit destroys the root scope (LevelPlayer with it) and this
            // screen's own scope in an order Unity does not define, so a tick can legitimately land
            // after the buffers are gone. Same guard shape as BaseInframeService's on LevelState.
            if (!_player.LevelFrameState.Initialized) return;

            var cameraTransform = _player.LevelFrameState.FrameInstances.CameraTransform;
            cameraTransform.ApplyTo(_camera, setAspect: true);
            _camera.rect = CameraMath.CalculateCameraTargetRect(cameraTransform.Aspect);

            var color = _player.LevelFrameState.FrameBackground.Value.ToColor();
            _cameraColor.Set(color);
        }
        
        public void Dispose()
        {
            if (!_camera) return;
            _camera.rect = new Rect(0f, 0f, 1f, 1f);
            _camera.ResetAspect();
        }
    }
}
