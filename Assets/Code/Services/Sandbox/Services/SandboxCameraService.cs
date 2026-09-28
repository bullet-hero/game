using System;
using BH.Core.Utils;
using BH.Services.Shared.Controls;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.Sandbox.Services
{
    // A FREE CAMERA THAT CANNOT FIGHT THE AVATAR, and every choice below follows from that. The Unity
    // camera is only a way of LOOKING: the avatar is clamped to the LEVEL camera and the arena's
    // hazards are parented to it (both simulation-side), and ControlService already reads the real
    // Unity camera for the cursor (its ViewRect exists for the editor's free viewport) - so moving it
    // moves nothing that plays. What could fight is a gesture, so the free camera takes only the
    // gestures steering never uses: the wheel and the MIDDLE button on a mouse (left steers, right
    // dashes), and two fingers on a touchscreen (one finger steers). A press over the panel is the
    // panel's - the same allow-list ControlPointerGuard answers for steering.
    //
    // OFF IS THE DEFAULT and means exactly what the sandbox did before the mode existed: the camera
    // sits on the level camera, which for this empty level is the default transform. Turning the mode
    // off, and "back to the camera", both put it there again; leaving the screen does too, since the
    // Unity camera belongs to the root and outlives this scope.

    /// <summary> The sandbox's optional free camera: pan and zoom over the arena, and back. </summary>
    public class SandboxCameraService : ITickable, IDisposable
    {
        /// <summary> Closest and farthest the free camera goes, as orthographic half-heights. </summary>
        public const float MinSize = 2f;

        public const float MaxSize = 40f;

        private const float WheelStep = 0.9f;

        private readonly Camera _camera;

        private VisualElement _surface;
        private bool _panning;
        private float2 _panLast;
        private bool _pinching;
        private float2 _pinchCenter;
        private float _pinchDistance;

        public SandboxCameraService(Camera camera)
        {
            _camera = camera;
        }

        /// <summary> Whether the free camera is on. Turning it off puts the camera back. </summary>
        public bool Free { get; private set; }

        /// <summary> The element the arena is seen through, for telling a press on the panel apart. </summary>
        public void SetSurface(VisualElement surface) => _surface = surface;

        public void SetFree(bool free)
        {
            Free = free;
            _panning = false;
            _pinching = false;
            if (!free) Recenter();
        }

        /// <summary> Puts the camera back on the level camera. </summary>
        public void Recenter() => CameraMath.DefaultCameraTransform.ApplyTo(_camera);

        public void Tick()
        {
            if (!Free) return;

            TickMouse();
            TickTouch();
        }

        public void Dispose() => Recenter();

        private void TickMouse()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;

            var position = (float2)mouse.position.ReadValue();

            var wheel = mouse.scroll.ReadValue().y;
            if (wheel != 0f && !IsOverUi(position))
                ZoomAt(position, math.pow(WheelStep, math.sign(wheel)));

            var middle = mouse.middleButton;
            if (middle.wasPressedThisFrame && !IsOverUi(position))
            {
                _panning = true;
                _panLast = position;
            }

            if (!middle.isPressed) _panning = false;
            if (!_panning) return;

            Pan(position - _panLast);
            _panLast = position;
        }

        private void TickTouch()
        {
            var touchscreen = Touchscreen.current;
            if (touchscreen == null) return;

            var count = 0;
            float2 a = default, b = default;
            foreach (var touch in touchscreen.touches)
            {
                if (!touch.isInProgress) continue;
                if (count == 0) a = touch.position.ReadValue();
                else if (count == 1) b = touch.position.ReadValue();
                count++;
            }

            if (count < 2)
            {
                _pinching = false;
                return;
            }

            var center = (a + b) * 0.5f;
            var distance = math.max(math.distance(a, b), 1f);

            if (!_pinching)
            {
                if (IsOverUi(center)) return;
                _pinching = true;
            }
            else
            {
                Pan(center - _pinchCenter);
                ZoomAt(center, _pinchDistance / distance);
            }

            _pinchCenter = center;
            _pinchDistance = distance;
        }

        // A screen delta becomes a world delta by the camera's own pixels-per-unit, and the camera
        // moves AGAINST it: the arena follows the pointer, as it does in the editor by default.
        private void Pan(float2 screenDelta)
        {
            if (Screen.height <= 0) return;

            var unitsPerPixel = _camera.orthographicSize * 2f / Screen.height;
            var move = screenDelta * unitsPerPixel;
            _camera.transform.position -= new Vector3(move.x, move.y, 0f);
        }

        // Zoomed TOWARD the point under the pointer: the world point there stays under it.
        private void ZoomAt(float2 screenPosition, float factor)
        {
            var before = ScreenToWorld(screenPosition);
            _camera.orthographicSize = math.clamp(_camera.orthographicSize * factor, MinSize, MaxSize);
            var after = ScreenToWorld(screenPosition);

            var shift = before - after;
            _camera.transform.position += new Vector3(shift.x, shift.y, 0f);
        }

        private float2 ScreenToWorld(float2 screenPosition)
        {
            var world = _camera.ScreenToWorldPoint(new Vector3(screenPosition.x, screenPosition.y, 0f));
            return new float2(world.x, world.y);
        }

        private bool IsOverUi(float2 screenPosition) =>
            _surface != null && ControlPointerGuard.IsOverUi(_surface, screenPosition);
    }
}
