using System;
using BH.Core.Utils;
using BH.GamePlayer;
using BH.GamePlayer.Utils;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Shared.Extensions;
using BH.Shared.Logging;
using BH.Shared.Profiling;
using BH.Shared.Rendering;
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

        private bool _rectApplied;
        private Camera _presenter;
        private RenderTexture _target;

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

            // levelInitialized does not mean the native frame state is alive: Play-mode exit destroys the
            // scopes in an undefined order. Same guard shape as BaseInframeService's on LevelState.
            if (!_player.LevelFrameState.Initialized) return;

            var cameraTransform = _player.LevelFrameState.FrameInstances.CameraTransform;
            cameraTransform.ApplyTo(_camera, setAspect: true);

            // Reported from the AUTHORED aspect rather than from the rect below, so that "was the
            // level animating its aspect on this frame" stays answerable once the letterbox stops
            // being a viewport - see the note beside `ReportCameraAspect`.
            Profile.ReportCameraAspect(cameraTransform.Aspect);

            LetterboxState.Viewport = CameraMath.CalculateCameraTargetRect(cameraTransform.Aspect);
            ApplyFullScreenRect();
            ApplyTarget();
            ApplyPresenter();

            var color = _player.CollidersOnly
                ? _player.CollidersOnlyBackground.ToColor()
                : _player.LevelFrameState.FrameBackground.Value.ToColor();
            _cameraColor.Set(color);
        }

        // `camera.rect` is not a transform and not the letterbox: URP sizes every target from it, so an
        // animating aspect reallocates the attachments each frame. The camera stays full-screen and
        // OverlayUICompositeFeature applies the letterbox. Docs/Issues/CAMERA_LETTERBOX_HISTORY.md

        /// <summary> Takes the camera back to the whole screen and keeps it there. Cheap to call
        /// every frame: it writes only when something else has moved the rect. </summary>
        private void ApplyFullScreenRect()
        {
            var screenWidth = Screen.width;
            var screenHeight = Screen.height;

            // Still reported, and it should now read zero movement forever - which is exactly the
            // property worth being able to check in a capture rather than assume.
            Profile.ReportCameraRect(screenWidth, screenHeight,
                _rectApplied ? screenWidth : 0, _rectApplied ? screenHeight : 0);

            if (_rectApplied) return;

            _rectApplied = true;
            _camera.rect = LetterboxState.FullScreen;
        }

        // The level renders into its own screen-sized texture: the descriptor never moves, and the composite
        // can only SAMPLE a RenderTexture (blitting the screen throws in render graph). Reallocated only
        // when screen size or MSAA changes; LevelFrame is published together. CAMERA_LETTERBOX_HISTORY.md
        private void ApplyTarget()
        {
            var width = Screen.width;
            var height = Screen.height;
            if (width <= 0 || height <= 0) return;

            // The sample count is part of the target's identity: URP takes the camera's MSAA from this
            // texture, so a target kept across a switch to FXAA would keep multisampling.
            var samples = ResolveSampleCount();

            if (_target != null && _target.width == width && _target.height == height &&
                _target.antiAliasing == samples)
            {
                if (_camera.targetTexture != _target) _camera.targetTexture = _target;
                if (!ReferenceEquals(OverlayUICompositeFeature.LevelFrame, _target))
                    OverlayUICompositeFeature.LevelFrame = _target;
                return;
            }

            // Detached first: a camera holding a texture that is about to be released renders into a
            // dead surface for the frame in between.
            _camera.targetTexture = null;
            ReleaseTarget();

            // Depth is required, not optional: render graph insists the output texture carries one and
            // logs a warning on EVERY frame without it (URP's `CreateBackbufferInfo`).
            _target = new RenderTexture(width, height, 24, RenderTextureFormat.Default)
            {
                name = "BH Level Frame",
                antiAliasing = samples,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };

            _target.Create();

            BHLogger.Log<GameCameraService>($"Level frame target: {width}x{height}, " +
                                            $"msaa {_target.antiAliasing}, depth {_target.depth}");

            _camera.targetTexture = _target;
            OverlayUICompositeFeature.LevelFrame = _target;
        }

        /// <summary> Samples the target is created with - the MSAA setting's; one under FXAA. </summary>
        private static int ResolveSampleCount()
        {
            AntiAliasingUtils.TryGetMsaaSampleCount(out var samples);
            return Mathf.Max(1, samples);
        }

        // A second camera exists only to present the frame: one with a target texture never touches the
        // screen, one with none has a URP frame whose colour target IS the screen, where the composite
        // runs. Created in code, since a scene object would outlive the service. CAMERA_LETTERBOX_HISTORY.md
        private void ApplyPresenter()
        {
            if (_presenter != null) return;

            _presenter = LevelFramePresenter.Create("BH Level Frame Presenter", _camera.depth + 1);
        }

        private void ReleasePresenter()
        {
            if (_presenter == null) return;

            UnityEngine.Object.Destroy(_presenter.gameObject);
            _presenter = null;
        }

        private void ReleaseTarget()
        {
            if (_target == null) return;

            _target.Release();
            UnityEngine.Object.Destroy(_target);
            _target = null;
        }

        public void Dispose()
        {
            if (!_camera) return;

            // Cleared rather than left behind: this scope can be rebuilt onto the same camera, and a
            // cache saying "the full screen is already applied" would then skip the first real write.
            _rectApplied = false;

            // Reset here, not trusted to the next writer: these statics are shared with every screen. The
            // camera is detached BEFORE the texture dies, or URP renders into a released surface.
            LetterboxState.Reset();
            OverlayUICompositeFeature.LevelFrame = null;

            _camera.targetTexture = null;
            ReleasePresenter();
            ReleaseTarget();

            _camera.rect = LetterboxState.FullScreen;
            _camera.ResetAspect();
        }
    }
}