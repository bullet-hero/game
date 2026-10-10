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
    // A free camera that cannot fight the avatar: the Unity camera only looks (the avatar and hazards live
    // on the level camera), and it takes only gestures steering never uses (wheel, middle button, two
    // fingers), never over the panel. OFF restores the level camera; so does leaving the screen.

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
