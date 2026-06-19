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

        private bool _isDown, _isDragging;
        private Vector3 _viewportStart;
        private Vector3 _cameraStart;
        
        private void OnPointerDown(PointerDownEvent e)
        {
            _isDown = true;

            // Debug.Log($"OnPointerDown, camera: {_camera.ScreenToViewportPoint(e.position)}");
            _viewportStart = _camera.ScreenToViewportPoint(e.position);
            _cameraStart = _camera.transform.position;
        }
        private void OnPointerMove(PointerMoveEvent e)
        {
            if (!_isDown) return;
            _isDragging = true;

            // Debug.Log($"OnPointerMove, camera: {_camera.ScreenToViewportPoint(e.position)}");
            var viewportPos = _camera.ScreenToViewportPoint(e.position);
            
            var delta = viewportPos - _viewportStart;
            var invertMultiplier = _settings.Invert ? new Vector2(-2f, 2f) : new Vector2(2f, -2f);
            delta.x = delta.x * invertMultiplier.x * _settings.MoveSensitivity.x * _camera.orthographicSize * _camera.aspect;
            delta.y = delta.y * invertMultiplier.y * _settings.MoveSensitivity.y * _camera.orthographicSize;
            
            _camera.transform.position = _cameraStart + delta;
        }
        private void OnPointerUp(PointerUpEvent e)
        {
            if (_isDown && !_isDragging)
            {
                Debug.Log($"Click {e.position}");
            }
            _isDragging = false;
            _isDown = false;
        }
        private void OnWheel(WheelEvent e) // only for mouse on PC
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