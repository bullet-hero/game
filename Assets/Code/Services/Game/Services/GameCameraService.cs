using System;
using BH.Core.Utils;
using BH.GamePlayer;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Shared.Extensions;
using BH.Shared.Profiling;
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
        private int _rectX;
        private int _rectY;
        private int _rectWidth;
        private int _rectHeight;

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
            ApplyRect(CameraMath.CalculateCameraTargetRect(cameraTransform.Aspect));

            var color = _player.LevelFrameState.FrameBackground.Value.ToColor();
            _cameraColor.Set(color);
        }

        // `camera.rect` IS NOT A TRANSFORM, and writing it every frame is not free the way writing
        // the transform above is: it decides the camera's pixel rect, which the render pipeline keys
        // its own state off. Writing it sixty times a second with a value that has not moved is work
        // for nothing, and that is what this removes - the value is a continuous float derived from
        // the authored aspect, so the unguarded write never once compared equal.
        //
        // WHAT THIS IS NOT IS A FIX FOR THE STUTTER DURING AN ASPECT ANIMATION. That was this
        // guard's original justification and a September 2026 device capture refuted it: inside the
        // affected windows the main thread sits in `WaitForJobGroupID/Idle` for 25 of 62 ms while
        // the jobs it waits on do 0.6 ms of work, and render-target reallocation
        // (`NRPRGComp_ExecuteInitializeResources`) does not appear at all. The guard is kept on its
        // own smaller merit and the real cause is still open - see the counters below, which exist
        // to settle it.
        //
        // THE GUARD COMPARES PIXELS, NOT THE NORMALIZED RECT, so float noise in an aspect cannot
        // force a write on its own, and a window that changes size re-fires it for free since the
        // same normalized rect then lands on different pixels.
        private void ApplyRect(Rect rect)
        {
            var screenWidth = Screen.width;
            var screenHeight = Screen.height;

            var x = Mathf.RoundToInt(rect.x * screenWidth);
            var y = Mathf.RoundToInt(rect.y * screenHeight);
            var width = Mathf.RoundToInt(rect.width * screenWidth);
            var height = Mathf.RoundToInt(rect.height * screenHeight);

            // Reported BEFORE the early return, because a counter that is only written when the rect
            // moves reads as though it never stopped moving - see the note in Profile itself. This
            // is also what makes "which frames did the letterbox move in, and which way" a question
            // a capture answers directly rather than one that has to be inferred from the level.
            Profile.ReportCameraRect(width, height, _rectApplied ? _rectWidth : 0,
                _rectApplied ? _rectHeight : 0);

            if (_rectApplied && x == _rectX && y == _rectY && width == _rectWidth && height == _rectHeight)
                return;

            _rectApplied = true;
            _rectX = x;
            _rectY = y;
            _rectWidth = width;
            _rectHeight = height;

            _camera.rect = rect;
        }

        public void Dispose()
        {
            if (!_camera) return;

            // Cleared rather than left behind: this scope can be rebuilt onto the same camera, and a
            // cache saying "the full screen is already applied" would then skip the first real write.
            _rectApplied = false;

            _camera.rect = new Rect(0f, 0f, 1f, 1f);
            _camera.ResetAspect();
        }
    }
}