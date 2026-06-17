using BH.Core.Utils;
using Unity.Mathematics;
using UnityEngine;

namespace BH.GamePlayer
{
    [CreateAssetMenu(menuName = "Game/Settings/" + nameof(LevelFrameStateSettings),
        fileName = nameof(LevelFrameStateSettings))]
    public class LevelFrameStateSettings : ScriptableObject
    {
        [field: Header("Values")]
        [field: SerializeField] public float LayerCoefficient { get; private set; } = 0.1f;
        [field: SerializeField] public float CameraHeight { get; private set; } = 10f;
        
        public float2 DefaultCameraSize => new(CameraHeight * ComponentsMath.GetRealAspect(), CameraHeight);
        
        /// <summary> Max instances in frame </summary>
        [field: Header("Limits")]
        [field: SerializeField] public int MaxFrameInstances { get; private set; } = 10000;
        [field: SerializeField] public int MaxFrameTracks { get; private set; } = 16;
        [field: SerializeField] public int MaxChildInherit { get; private set; } = 16;
    }
}