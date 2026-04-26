using Core;
using LightSide;
using UnityEngine;
using UnityEngine.VFX;

namespace BH.Player
{
    [CreateAssetMenu(menuName = "Game/Settings/" + nameof(LevelPlayerSettings),
        fileName = nameof(LevelPlayerSettings))]
    public class LevelPlayerSettings : ScriptableObject
    {
        [field: SerializeField] public LevelStateSettings StateSettings { get; private set; }
        [field: SerializeField] public LevelFrameStateSettings FrameStateSettings { get; private set; }
        
        [field: Header("Resources")]
        [field: SerializeField] public Mesh TextureMesh { get; private set; }
        [field: SerializeField] public VisualEffect UniversalVFX { get; private set; }
        [field: SerializeField] public AudioSource TrackPrefab { get; private set; }
        [field: SerializeField] public UniTextWorld TextPrefab { get; private set; }
        [field: SerializeField] public UniTextWorld TextCachePrefab { get; private set; }
        
        [field: Header("Effects")]
        [field: SerializeField] public float TargetDeltaTime { get; private set; } = 0.01f;
        [field: SerializeField] public float MaxScrubTime { get; private set; } = 10f;
        
        [field: Header("Audios")]
        [field: SerializeField] public float MaxDiffTime { get; private set; } = 0.2f;
        [field: SerializeField] public bool UseScrubTime { get; private set; } = true;
        [field: SerializeField] public float ScrubTime { get; private set; } = 0.1f;
        
        [field: Header("Values")]
        [field: SerializeField] public int ResourceDefaultWebTimeout { get; private set; } = 10;
        
        // approximate size for min/max coordinates, because this allows
        // to calculate collision detection with at least 3 digits precision
        // S_max = (0.5·10⁻ᵈ) / (2ε) = 10⁻ᵈ / (4ε) = 2²¹ · 10⁻ᵈ = 2 097 152 · 10⁻ᵈ
        // d = 2, S_max = 20971.52, make this 10k for more beauty.
        [field: SerializeField] public float CoordBound { get; private set; } = 10000;
    }
}