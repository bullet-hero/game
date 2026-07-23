using System;
using BH.Core.Utils;
using BH.GamePlayer;
using BH.Services.Root.Models;
using BH.Shared.Extensions;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using VContainer.Unity;

namespace BH.Services.Game.Services
{
    /// <summary>
    /// Drives the real Unity Camera every tick from the simulated CameraTransform, and locks its
    /// viewport (Camera.rect) + aspect to the level's authored target aspect (ScreenLimit) instead
    /// of the previous "full-bleed render + black world-space bar objects" approach
    /// (InframeCameraBordersService, removed - see BuildCameraJob's matching change: screenSize is
    /// now always exactly targetAspect * zoom, no real-vs-target bleed to account for).
    ///
    /// This is real letterboxing at the rendering level: everything the main camera draws,
    /// INCLUDING post-processing (Volume), is naturally confined to the correct aspect - nothing to
    /// crop/mask afterward, and screen-space effects (Vignette, Lens Distortion, ...) are correctly
    /// centered/scaled relative to the authored aspect instead of the real device aspect.
    ///
    /// A second, dedicated background camera (lower depth, renders nothing, Solid Color clear)
    /// covers the full screen first so the letterbox bars always show a clean color instead of
    /// whatever was left over from the previous frame. UI (UI Toolkit, Screen Space Overlay) is
    /// untouched by any of this - it already composites across the full screen independently of any
    /// camera's viewport (see BH.Core.Utils.UIMath.GetResolutionUI, which reads Screen.width/height
    /// directly, not any specific camera's rect).
    /// </summary>
    public class GameCameraService : ITickable, IDisposable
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
                var cameraTransform = _player.LevelFrameState.FrameInstances.CameraTransform;
                cameraTransform.ApplyTo(_camera, setAspect: true);
                _camera.rect = CameraMath.CalculateCameraTargetRect(cameraTransform.Aspect);
                _camera.backgroundColor = _player.LevelFrameState.FrameBackground.Value.ToColor();
            }
            else _camera.backgroundColor = Color.black;
        }
        
        public void Dispose()
        {
            if (!_camera) return;
            _camera.rect = new Rect(0f, 0f, 1f, 1f);
            _camera.ResetAspect();
        }
    }
}
