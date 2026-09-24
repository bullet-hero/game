using System;
using BH.Core.Utils;
using BH.GamePlayer;
using BH.GamePlayer.Utils;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Services.Shared.Launch;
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
        private readonly LaunchCameraPath _path;

        private bool _rectApplied;
        private Rect _directRect;
        private Camera _presenter;
        private RenderTexture _target;

        public GameCameraService(Camera camera, CameraColorService cameraColor, PlayData playData, LevelPlayer player,
            LaunchArgsService launch)
        {
            _camera = camera;
            _cameraColor = cameraColor;
            _playData = playData;
            _player = player;
            _path = launch.Args.CameraPath ?? LaunchCameraPath.Offscreen;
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

            // Reported from the AUTHORED aspect rather than from the rect below, so that "was the
            // level animating its aspect on this frame" stays answerable once the letterbox stops
            // being a viewport - see the note beside `ReportCameraAspect`.
            Profile.ReportCameraAspect(cameraTransform.Aspect);

            LetterboxState.Viewport = CameraMath.CalculateCameraTargetRect(cameraTransform.Aspect);

            if (_path == LaunchCameraPath.Direct)
            {
                ApplyDirectRect();
            }
            else
            {
                ApplyFullScreenRect();
                ApplyTarget();
                ApplyPresenter();
            }

            var color = _player.LevelFrameState.FrameBackground.Value.ToColor();
            _cameraColor.Set(color);
        }

        // `camera.rect` IS NOT A TRANSFORM, AND IT IS NOT THE LETTERBOX EITHER, ANY MORE. It decides
        // the camera's pixel rect, which URP sizes every intermediate target from
        // (`cameraData.scaledWidth`, via `CreateRenderTextureDescriptor`) - so a viewport derived
        // from an animating aspect is a new colour, depth and MSAA attachment set every frame, which
        // the render graph pool can never hit. On Android that cost 30 to 45 ms per frame against 20
        // for the same letterbox standing still, and the bill lands on the frame AFTER the one that
        // moved, which is why it read as unattributable for so long.
        //
        // So the camera is full-screen and stays full-screen, the authored aspect still goes to
        // `camera.aspect` - meaning URP renders the level STRETCHED across the whole screen - and
        // the letterbox is applied by `OverlayUICompositeFeature`, which scales that frame back down
        // into `LetterboxState.Viewport` and paints the bars around it. The stretch is undone
        // exactly; the descriptor never moves.
        //
        // `Docs/Issues/CAMERA_LETTERBOX_HISTORY.md` is the measurement, including the hypotheses it
        // refuted - the bars, the write itself, and the fragment cost of drawing the whole screen.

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

        // `--camera-path direct` ONLY: the path before the letterbox fix, kept so one build can be
        // measured against itself. The letterbox goes back into `camera.rect`, so an aspect animation
        // reallocates URP's targets every frame again - that stall is known and is not what this path
        // is for; it answers what the offscreen target and the second camera cost on a still frame.
        // LetterboxState is still written above, so the composite paints the same bars and a pointer
        // still maps into the same rect.

        /// <summary> Writes the letterbox into <c>camera.rect</c>, only when it moved. </summary>
        private void ApplyDirectRect()
        {
            var rect = LetterboxState.Viewport;
            if (_rectApplied && rect == _directRect) return;

            _rectApplied = true;
            _directRect = rect;
            _camera.rect = rect;
        }

        // THE LEVEL RENDERS INTO ITS OWN TEXTURE, and the texture is the second half of why the
        // descriptor never moves: the viewport is the whole target and the target is a fixed size, so
        // URP's `cameraTargetDescriptor` has nothing left to follow. It is also the only form the
        // finished frame can take that the composite is able to SAMPLE - the screen itself is an
        // identity with no RenderTexture behind it, and blitting from it throws inside render graph
        // (measured: 656 aborted frames in 24 seconds, each leaving the previous one on display).
        //
        // SCREEN-SIZED ON PURPOSE. The letterbox rect can never need more, so the texture never has
        // to grow, and rendering the level at full resolution and scaling it down into a smaller rect
        // supersamples it rather than costing anything - the whole-screen render was measured at no
        // cost on this device, `Docs/Issues/CAMERA_LETTERBOX_HISTORY.md`.
        //
        // Reallocated only when the screen's size or the MSAA sample count changes - a rotation or a
        // window drag, or the anti-aliasing setting. `OverlayUICompositeFeature.LevelFrame` is published in the same
        // breath, because a composite holding last resolution's texture would present a stale frame.
        private void ApplyTarget()
        {
            var width = Screen.width;
            var height = Screen.height;
            if (width <= 0 || height <= 0) return;

            // THE SAMPLE COUNT IS PART OF THE TARGET'S IDENTITY, not only its size: URP takes the
            // camera's MSAA from this texture, so a target kept across a switch to FXAA would go on
            // multisampling the whole frame - the exact cost that switch exists to remove on a phone
            // (`GameSavesFlow.ApplyPlatformGraphics`). One property read a frame; a switch happens in
            // the settings screen, never mid-frame.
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

            if (_path == LaunchCameraPath.Memoryless)
                _target.memorylessMode = RenderTextureMemoryless.Depth | RenderTextureMemoryless.MSAA;

            _target.Create();

            BHLogger.Log<GameCameraService>($"Level frame target: {width}x{height}, path {_path}, " +
                                            $"msaa {_target.antiAliasing}, depth {_target.depth}, " +
                                            $"memoryless {_target.memorylessMode}");

            _camera.targetTexture = _target;
            OverlayUICompositeFeature.LevelFrame = _target;
        }

        // `Lean` and `Memoryless` are `--camera-path` measurements, kept so the numbers in
        // `Docs/Issues/CAMERA_LETTERBOX_HISTORY.md` stay reproducible: `Lean` forces one sample
        // whatever the setting says, which is what the FXAA setting now does on its own.

        /// <summary> Samples the target is created with: the MSAA setting's, or one on `Lean`. </summary>
        private int ResolveSampleCount()
        {
            if (_path == LaunchCameraPath.Lean) return 1;

            AntiAliasingUtils.TryGetMsaaSampleCount(out var samples);
            return Mathf.Max(1, samples);
        }

        // A SECOND CAMERA EXISTS ONLY TO PRESENT THE FRAME, and it is the piece that makes rendering
        // the level offscreen legal at all. A camera with a target texture never touches the screen,
        // so nothing in its own render graph can put the frame there: `activeColorTexture` and
        // `backBufferColor` both resolve to the texture, and importing the screen by hand resolves to
        // the Game view's WINDOW in the editor rather than to the surface the game renders at - two
        // builds were spent on that route, `Docs/Issues/CAMERA_LETTERBOX_HISTORY.md`. A camera with no
        // target of its own has an ordinary URP frame whose colour target IS the screen, so
        // OverlayUICompositeFeature composites there exactly as it does on every other screen.
        //
        // It draws nothing itself - `LevelFramePresenter` strips it down to that, and carries what it
        // costs. Created in code rather than placed in the scene because it is an implementation
        // detail of this service's lifetime, and a scene object would outlive it. Its depth puts it
        // strictly after the level's own camera, which is the whole point of the pair: the frame has
        // to be finished before anything can present it.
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

            // Reset HERE rather than trusted to the next writer: every other screen shares these
            // statics, and a level that has gone away must not leave the menu boxed into its aspect
            // or the composite presenting a texture nothing renders into any more. The camera is
            // detached from the target BEFORE the texture dies, or URP spends a frame rendering into
            // a released surface.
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