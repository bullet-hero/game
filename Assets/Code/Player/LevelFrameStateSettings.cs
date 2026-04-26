using Core;
using UnityEngine;

namespace BH.Player
{
    [CreateAssetMenu(menuName = "Game/Settings/" + nameof(LevelFrameStateSettings),
        fileName = nameof(LevelFrameStateSettings))]
    public class LevelFrameStateSettings : ScriptableObject
    {
        [field: SerializeField] public LevelStateSettings StateSettings { get; private set; }
        
        [field: Header("Values")]
        [field: SerializeField] public float LayerCoefficient { get; private set; } = 0.1f;
        [field: SerializeField] public float CameraHeight { get; private set; } = 10f;
        
        /// <summary> Max instances in frame </summary>
        [field: Header("Limits")]
        [field: SerializeField] public int MaxFrameInstances { get; private set; } = 10000;
        [field: SerializeField] public int MaxFrameTracks { get; private set; } = 16;
    }
}