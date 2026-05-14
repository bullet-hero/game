using UI.Base;
using UI.Settings;
using UnityEngine;
using UnityEngine.UIElements;

namespace UI.Elements
{
    [UxmlElement]
    public partial class CameraDragViewportElement : VisualElement, IVisualElementInitialize, IVisualElementDispose
    {
        [UxmlAttribute] public CameraDragViewportSettings Settings;
        
        public Camera Camera;
        
        public CameraDragViewportElement()
        {
            RegisterCallback<PointerDownEvent>(OnPointerDown);
            RegisterCallback<PointerMoveEvent>(OnPointerMove);
            RegisterCallback<PointerUpEvent>(OnPointerUp);
            RegisterCallback<WheelEvent>(OnWheel);
        }
        public void Initialize()
        {
            Camera.transform.position = Settings.DefaultPosition;
            Camera.orthographicSize = Settings.DefaultSize;
        }
        public void Dispose()
        {
            
        }

        private bool _isDown, _isDragging;
        private Vector3 _viewportStart;
        private Vector3 _cameraStart;
        
        private void OnPointerDown(PointerDownEvent e)
        {
            _isDown = true;

            // Debug.Log($"OnPointerDown, camera: {Camera.ScreenToViewportPoint(e.position)}");
            _viewportStart = Camera.ScreenToViewportPoint(e.position);
            _cameraStart = Camera.transform.position;
        }
        private void OnPointerMove(PointerMoveEvent e)
        {
            if (!_isDown) return;
            _isDragging = true;

            // Debug.Log($"OnPointerMove, camera: {Camera.ScreenToViewportPoint(e.position)}");
            var viewportPos = Camera.ScreenToViewportPoint(e.position);
            
            var delta = viewportPos - _viewportStart;
            var invertMultiplier = Settings.Invert ? new Vector2(-2f, 2f) : new Vector2(2f, -2f);
            delta.x = delta.x * invertMultiplier.x * Settings.MoveSensitivity.x * Camera.orthographicSize * Camera.aspect;
            delta.y = delta.y * invertMultiplier.y * Settings.MoveSensitivity.y * Camera.orthographicSize;
            
            Camera.transform.position = _cameraStart + delta;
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
            var scrollMultiplier = 1f + delta * Settings.WheelMultiplier;
            
            if (Settings.ZoomToMouse)
            {
                var lastMousePos = Camera.ScreenToWorldPoint(e.mousePosition);
                
                var size = Camera.orthographicSize * scrollMultiplier;
                size = Mathf.Clamp(size, Settings.MinSize, Settings.MaxSize);
                Camera.orthographicSize = size;
                
                var mousePos = Camera.ScreenToWorldPoint(e.mousePosition);
                var deltaPos = mousePos - lastMousePos;
                deltaPos.y *= -1f;
                Camera.transform.position -= deltaPos;
            }
            else
            {
                var size = Camera.orthographicSize * scrollMultiplier;
                size = Mathf.Clamp(size, Settings.MinSize, Settings.MaxSize);
                Camera.orthographicSize = size;
            }
        }
    }
}