using Unity.Mathematics;
using UnityEngine;

namespace BH.Services.GameEditor.Settings
{
    [CreateAssetMenu(menuName = "UI/" + nameof(CameraDragViewportSettings),
        fileName = nameof(CameraDragViewportSettings))]
    public class CameraDragViewportSettings : ScriptableObject
    {
        [field: Header("Settings")]
        [field: SerializeField] public float MinSize { get; private set; } = 0.1f;
        [field: SerializeField] public float MaxSize { get; private set; } = 100f;
        [field: SerializeField] public float WheelMultiplier { get; private set; } = 0.1f;
        [field: SerializeField] public Vector2 MoveSensitivity { get; private set; } = new(1f, 1f);
        [field: SerializeField] public bool Invert { get; private set; } = true;
        [field: SerializeField] public bool ZoomToMouse { get; private set; } = true;
        [field: SerializeField] public float PinchToZoomEpsilon { get; private set; } = 0.001f;

        public float2 InvertMultiplier => Invert ? new float2(-1) : new float2(1f);
        
        [field: Header("Defaults")]
        [field: SerializeField] public Vector2 DefaultPosition { get; private set; } = Vector2.zero;
        [field: SerializeField] public float DefaultSize { get; private set; } = 5f;
    }
}