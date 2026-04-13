using Core;
using UnityEngine;
using UnityEngine.VFX;

namespace BH.Player
{
    [CreateAssetMenu(menuName = "Game/" + nameof(LevelPlayerSettings),
        fileName = nameof(LevelPlayerSettings))]
    public class LevelPlayerSettings : ScriptableObject
    {
        [field: SerializeField] public LevelStateSettings StateSettings { get; private set; }
        [field: SerializeField] public LevelFrameStateSettings FrameStateSettings { get; private set; }
        
        [field: Header("Resources")]
        [field: SerializeField] public Mesh TextureMesh { get; private set; }
        [field: SerializeField] public VisualEffect UniversalVFX { get; private set; }

    }
}