using System.Collections.Generic;
using BH.Services.GameEditor.Settings;
using SimpleUITK;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    public class FreeDragCameraView : View
    {
        private readonly Camera _camera;
        private readonly CameraDragViewportSettings _settings;
        
        private readonly Dictionary<int, Vector2> _activePointers = new();
        private float _prevPinchDistance;
        private Vector2 _prevPinchCenter;

        public FreeDragCameraView(Camera camera, CameraDragViewportSettings settings, VisualElement root) : base(root)
        {
            _camera = camera;
            _settings = settings;
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            Root.RegisterCallback<PointerDownEvent>(OnPointerDown);
            Root.RegisterCallback<PointerMoveEvent>(OnPointerMove);
            Root.RegisterCallback<PointerUpEvent>(OnPointerUp);
            Root.RegisterCallback<WheelEvent>(OnWheel);

            _camera.transform.position = _settings.DefaultPosition;
            _camera.orthographicSize = _settings.DefaultSize;
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            Root.UnregisterCallback<PointerDownEvent>(OnPointerDown);
            Root.UnregisterCallback<PointerMoveEvent>(OnPointerMove);
            Root.UnregisterCallback<PointerUpEvent>(OnPointerUp);
            Root.UnregisterCallback<WheelEvent>(OnWheel);
        }
        
        private Vector3 _viewportStart;
        private Vector3 _cameraStart;
        
        private void OnPointerDown(PointerDownEvent e)
        {
            _activePointers[e.pointerId] = e.position;
            
            if (_activePointers.Count == 1)
            {
                _viewportStart = _camera.ScreenToViewportPoint(e.position);
                _cameraStart = _camera.transform.position;
            }
            else if (_activePointers.Count == 2)
            {
                StartPinch();
            }
        }
        private void OnPointerMove(PointerMoveEvent e)
        {
            if (!_activePointers.ContainsKey(e.pointerId)) return;
            
            _activePointers[e.pointerId] = e.position;

            if (_activePointers.Count == 1)
            {
                var viewportPos = _camera.ScreenToViewportPoint(e.position);
                var delta = viewportPos - _viewportStart;
                var invertMultiplier = _settings.Invert ? new Vector2(-2f, 2f) : new Vector2(2f, -2f);
                delta.x = delta.x * invertMultiplier.x * _settings.MoveSensitivity.x * _camera.orthographicSize * _camera.aspect;
                delta.y = delta.y * invertMultiplier.y * _settings.MoveSensitivity.y * _camera.orthographicSize;

                _camera.transform.position = _cameraStart + delta;
            }
            else if (_activePointers.Count >= 2)
            {
                HandlePinch();
            }
        }
        private void OnPointerUp(PointerUpEvent e)
        {
            _activePointers.Remove(e.pointerId);
            
            if (_activePointers.Count == 1)
            {
                var firstPointerPos = GetFirstPointerPosition();
                _viewportStart = _camera.ScreenToViewportPoint(firstPointerPos);
                _cameraStart = _camera.transform.position;
            }
        }

        private void StartPinch()
        {
            var pointers = GetFirstTwoPointers();
            _prevPinchCenter = (pointers.Item1 + pointers.Item2) * 0.5f;
            _prevPinchDistance = Vector2.Distance(pointers.Item1, pointers.Item2);
        }
        private void HandlePinch()
        {
            var pointers = GetFirstTwoPointers();
            var currentCenter = (pointers.Item1 + pointers.Item2) * 0.5f;
            var currentDistance = Vector2.Distance(pointers.Item1, pointers.Item2);

            if (_prevPinchDistance > 0.001f)
            {
                var scaleFactor = _prevPinchDistance / currentDistance;
                var newSize = _camera.orthographicSize * scaleFactor;
                newSize = Mathf.Clamp(newSize, _settings.MinSize, _settings.MaxSize);
                _camera.orthographicSize = newSize;
                
                var worldPrev = _camera.ScreenToWorldPoint(new Vector3(_prevPinchCenter.x, _prevPinchCenter.y, _camera.nearClipPlane));
                var worldCurr = _camera.ScreenToWorldPoint(new Vector3(currentCenter.x, currentCenter.y, _camera.nearClipPlane));
                var deltaWorld = worldPrev - new Vector3(worldCurr.x, -worldCurr.y, worldCurr.z);
                _camera.transform.position += deltaWorld;
            }

            _prevPinchCenter = currentCenter;
            _prevPinchDistance = currentDistance;
        }
        private Vector2 GetFirstPointerPosition()
        {
            using var enumerator = _activePointers.Values.GetEnumerator();
            enumerator.MoveNext();
            return enumerator.Current;
        }
        private (Vector2, Vector2) GetFirstTwoPointers()
        {
            using var enumerator = _activePointers.Values.GetEnumerator();
            enumerator.MoveNext();
            var p1 = enumerator.Current;
            enumerator.MoveNext();
            var p2 = enumerator.Current;
            return (p1, p2);
        }
        private void OnWheel(WheelEvent e)
        {
            var delta = e.delta.y;
            var scrollMultiplier = 1f + delta * _settings.WheelMultiplier;

            if (_settings.ZoomToMouse)
            {
                var lastMousePos = _camera.ScreenToWorldPoint(e.mousePosition);
                var size = _camera.orthographicSize * scrollMultiplier;
                size = Mathf.Clamp(size, _settings.MinSize, _settings.MaxSize);
                _camera.orthographicSize = size;
                var mousePos = _camera.ScreenToWorldPoint(e.mousePosition);
                var deltaPos = mousePos - lastMousePos;
                deltaPos.y *= -1f;
                _camera.transform.position -= deltaPos;
            }
            else
            {
                var size = _camera.orthographicSize * scrollMultiplier;
                size = Mathf.Clamp(size, _settings.MinSize, _settings.MaxSize);
                _camera.orthographicSize = size;
            }
        }
    }
}