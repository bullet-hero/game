using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using BH.Shared.Extensions;
using BH.Shared.Logging;
using BH.Shared.Rendering;
using BH.GamePlayer;
using BH.GamePlayer.Utils;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace BH.Services.GameEditor.VideoExport
{
    // A CAMERA OF ITS OWN, never the editor's. The editor camera is a free camera the author flies
    // around; the level's camera is only ever an overlay there (InframeCameraRectService). This one
    // is placed where the level's camera is, every frame, exactly as GameCameraService places the game
    // one - and it renders into a texture this class owns, at the export's size rather than the
    // window's, so the video does not depend on how big the editor window happens to be.
    //
    // IT IS EXCLUDED FROM THE UI COMPOSITE (OverlayUICompositeFeature.ExcludedCamera): a camera with a
    // target texture still resolves a final target, so without that the editor UI and the letterbox
    // bars would be drawn into every frame of the video.
    //
    // THE LETTERBOX IS camera.rect HERE, unlike the game, which keeps the camera full-screen because
    // a moving rect reallocates URP's intermediate targets every frame. An export is offline: a frame
    // that costs more costs time, not a dropped frame, and the rect keeps the picture undistorted
    // without a second blit. The whole target is cleared black first, since a camera clears only
    // its own rect.
    //
    // READBACK ORDER: the blit and the readback request ride ONE command buffer executed at the end
    // of this camera's render, so the readback cannot overtake the frame it reads. Callbacks can
    // arrive out of order across frames, so a small reorder buffer hands frames to the encoder
    // strictly by index - ffmpeg's stdin has no notion of which frame it is being given.

    /// <summary> Renders the level's camera view into a fixed-size texture and reads every armed
    /// frame back to the CPU, in order, for the encoder thread. </summary>
    public sealed class VideoFrameCapture : IDisposable
    {
        /// <summary> Frames between "readback requested" and "encoder finished with the buffer". </summary>
        public const int MaxFramesInFlight = 8;

        private readonly ConcurrentBag<byte[]> _pool = new();
        private readonly Dictionary<int, byte[]> _reorder = new();

        private readonly BlockingCollection<(int Index, byte[] Data)> _frames =
            new(new ConcurrentQueue<(int, byte[])>());

        private GameObject _host;
        private Camera _camera;
        private RenderTexture _target;
        private RenderTexture _resolved;
        private int _width;
        private int _height;
        private int _armedIndex = -1;
        private int _nextToDeliver;
        private int _inFlight;
        private string _failure;

        /// <summary> Frames armed but not yet handed back by the encoder. </summary>
        public int InFlight => Volatile.Read(ref _inFlight);

        /// <summary> Frames handed to <see cref="Frames"/> so far - every index below this one. </summary>
        public int Delivered => _nextToDeliver;

        /// <summary> Set when a readback failed; the export must stop. </summary>
        public string Failure => Volatile.Read(ref _failure);

        /// <summary> The frames, in index order, for the encoder thread. Completed by
        /// <see cref="CompleteAdding"/>. </summary>
        public BlockingCollection<(int Index, byte[] Data)> Frames => _frames;

        /// <summary> The texture the last frame was resolved into, for a live preview. </summary>
        public Texture Preview => _resolved;

        public void Begin(Camera main, int width, int height, bool postProcessing)
        {
            _width = width;
            _height = height;

            var msaa = ExportCameraUtils.MsaaSamples();

            _target = new RenderTexture(width, height, GraphicsFormat.R8G8B8A8_UNorm, GraphicsFormat.D24_UNorm_S8_UInt)
            {
                antiAliasing = msaa,
                name = "BH Video Export Target",
            };
            _target.Create();
            _resolved = new RenderTexture(width, height, GraphicsFormat.R8G8B8A8_UNorm, GraphicsFormat.None)
            {
                name = "BH Video Export Resolved",
            };
            _resolved.Create();

            _host = new GameObject("BH Video Export Camera") { hideFlags = HideFlags.HideAndDontSave };
            _camera = _host.AddComponent<Camera>();
            _camera.orthographic = main.orthographic;
            _camera.cullingMask = main.cullingMask;
            _camera.nearClipPlane = main.nearClipPlane;
            _camera.farClipPlane = main.farClipPlane;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = Color.black;
            _camera.depth = main.depth - 1;
            _camera.allowHDR = false;
            _camera.targetTexture = _target;

            ExportCameraUtils.CopyUrpSettings(_camera, main, postProcessing);

            for (var i = 0; i < MaxFramesInFlight + 2; i++) _pool.Add(new byte[width * height * 4]);

            OverlayUICompositeFeature.ExcludedCamera = _camera;
            RenderPipelineManager.endCameraRendering += OnEndCameraRendering;
        }

        /// <summary> Places the camera where the level's camera is this frame and clears the target,
        /// so the letterbox bars are black. Main thread, before this frame renders. With
        /// <paramref name="render"/> false the camera is switched off for the frame instead: a substep
        /// or a hold draws nothing anybody keeps. </summary>
        public void Apply(in LevelFrameState frame, bool render = true)
        {
            if (_camera == null) return;
            _camera.enabled = render;
            if (!render || !frame.Initialized) return;

            var cameraTransform = frame.FrameInstances.CameraTransform;
            _camera.rect = LetterboxRect(_width / (float)_height, cameraTransform.Aspect);
            cameraTransform.ApplyTo(_camera, setAspect: true);
            _camera.backgroundColor = frame.FrameBackground.Value.ToColor();

            var previous = RenderTexture.active;
            RenderTexture.active = _target;
            GL.Clear(true, true, Color.black);
            RenderTexture.active = previous;
        }

        /// <summary> Switches the export camera on or off outside of frame stepping (the sound pass). </summary>
        public void SetRendering(bool render)
        {
            if (_camera != null) _camera.enabled = render;
        }

        /// <summary> Arms one readback, of the next render of this camera, as frame
        /// <paramref name="index"/>. </summary>
        public void Capture(int index)
        {
            Interlocked.Increment(ref _inFlight);
            _armedIndex = index;
        }

        /// <summary> Blocks the main thread until fewer than <see cref="MaxFramesInFlight"/> frames are
        /// in flight - never by pausing the simulation, which would break the bot's determinism. </summary>
        public void WaitForSpace(CancellationToken token)
        {
            if (InFlight < MaxFramesInFlight) return;

            AsyncGPUReadback.WaitAllRequests();
            while (InFlight >= MaxFramesInFlight && Failure == null && !token.IsCancellationRequested)
                Thread.Sleep(1);
        }

        /// <summary> Forces every pending readback to complete (its callback runs here). </summary>
        public void Flush() => AsyncGPUReadback.WaitAllRequests();

        /// <summary> Gives a buffer back once the encoder wrote it. Any thread. </summary>
        public void Return(byte[] buffer)
        {
            _pool.Add(buffer);
            Interlocked.Decrement(ref _inFlight);
        }

        /// <summary> No more frames will come; the encoder's loop ends when it drains the queue. </summary>
        public void CompleteAdding()
        {
            if (!_frames.IsAddingCompleted) _frames.CompleteAdding();
        }

        public void Dispose()
        {
            RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
            if (OverlayUICompositeFeature.ExcludedCamera == _camera) OverlayUICompositeFeature.ExcludedCamera = null;
            CompleteAdding();

            if (_camera != null) _camera.targetTexture = null;
            if (_host != null) UnityEngine.Object.Destroy(_host);
            if (_target != null) _target.Release();
            if (_resolved != null) _resolved.Release();
            if (_target != null) UnityEngine.Object.Destroy(_target);
            if (_resolved != null) UnityEngine.Object.Destroy(_resolved);
            _host = null;
            _camera = null;
            _target = null;
            _resolved = null;
        }

        /// <summary> The normalized rect a picture of <paramref name="levelAspect"/> occupies inside an
        /// output of <paramref name="outputAspect"/>: full width with bars above and below, or full
        /// height with bars at the sides. </summary>
        public static Rect LetterboxRect(float outputAspect, float levelAspect)
        {
            if (levelAspect <= 0f || outputAspect <= 0f || float.IsNaN(levelAspect)) return new Rect(0f, 0f, 1f, 1f);

            if (levelAspect > outputAspect)
            {
                var height = outputAspect / levelAspect;
                return new Rect(0f, (1f - height) * 0.5f, 1f, height);
            }

            var width = levelAspect / outputAspect;
            return new Rect((1f - width) * 0.5f, 0f, width, 1f);
        }

        private void OnEndCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            if (camera != _camera || _armedIndex < 0) return;

            var index = _armedIndex;
            _armedIndex = -1;

            using var cmd = new CommandBuffer { name = "BH Video Export Readback" };
            cmd.Blit(_target, _resolved);
            cmd.RequestAsyncReadback(_resolved, 0, TextureFormat.RGBA32, request => OnReadback(request, index));
            context.ExecuteCommandBuffer(cmd);
            context.Submit();
        }

        private void OnReadback(AsyncGPUReadbackRequest request, int index)
        {
            try
            {
                if (request.hasError)
                {
                    Volatile.Write(ref _failure, $"GPU readback of frame {index} failed.");
                    Interlocked.Decrement(ref _inFlight);
                    return;
                }

                if (!_pool.TryTake(out var buffer)) buffer = new byte[_width * _height * 4];

                var data = request.GetData<byte>();
                NativeArray<byte>.Copy(data, buffer, Math.Min(data.Length, buffer.Length));

                _reorder[index] = buffer;
                while (_reorder.TryGetValue(_nextToDeliver, out var next))
                {
                    _reorder.Remove(_nextToDeliver);
                    if (!_frames.IsAddingCompleted) _frames.Add((_nextToDeliver, next));
                    _nextToDeliver++;
                }
            }
            catch (Exception e)
            {
                BHLogger.LogException<VideoFrameCapture>(e);
                Volatile.Write(ref _failure, e.Message);
            }
        }
    }
}