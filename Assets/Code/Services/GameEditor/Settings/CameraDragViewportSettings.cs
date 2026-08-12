using Unity.Mathematics;
using UnityEngine;

namespace BH.Services.GameEditor.Settings
{
    [CreateAssetMenu(menuName = "UI/" + nameof(CameraDragViewportSettings),
        fileName = nameof(CameraDragViewportSettings))]
    public class CameraDragViewportSettings : ScriptableObject
    {
        [Header("Settings")]
        [SerializeField] private float _minSize = 0.1f;
        public float MinSize => _minSize;
        [SerializeField] private float _maxSize = 100f;
        public float MaxSize => _maxSize;
        [SerializeField] private float _wheelMultiplier = 0.1f;
        public float WheelMultiplier => _wheelMultiplier;
        [SerializeField] private Vector2 _moveSensitivity = new(1f, 1f);
        public Vector2 MoveSensitivity => _moveSensitivity;
        [SerializeField] private bool _invert = true;
        public bool Invert => _invert;
        [SerializeField] private bool _zoomToMouse = true;
        public bool ZoomToMouse => _zoomToMouse;
        [SerializeField] private float _pinchToZoomEpsilon = 0.001f;
        public float PinchToZoomEpsilon => _pinchToZoomEpsilon;

        public float2 InvertMultiplier => Invert ? new float2(-1) : new float2(1f);
        
        [Header("Defaults")]
        [SerializeField] private Vector2 _defaultPosition = Vector2.zero;
        public Vector2 DefaultPosition => _defaultPosition;
        [SerializeField] private float _defaultSize = 5f;
        public float DefaultSize => _defaultSize;
    }
}