using BH.Core.Utils;
using BH.Shared;
using BH.Shared.Transforms;
using Unity.Mathematics;
using UnityEngine;

namespace BH.GamePlayer
{
    [CreateAssetMenu(menuName = "Game/Player/" + nameof(LevelPlayerSettings),
        fileName = nameof(LevelPlayerSettings))]
    public class LevelPlayerSettings : ScriptableObject
    {
        [field: Header("Values")]
        [field: SerializeField] public float LayerCoefficient { get; private set; } = 0.1f;
        [field: SerializeField] public float CameraHeight { get; private set; } = 10f;
        
        public float2 DefaultCameraSize => new(CameraHeight * ComponentsMath.GetRealAspect(), CameraHeight);
        public RectTransform2D DefaultCameraTransform => new(defaults.position, defaults.layer, defaults.rotation,
            DefaultCameraSize, defaults.scale, defaults.anchor_min, defaults.anchor_max, defaults.pivot);
        
        /// <summary> Max instances in frame </summary>
        [field: Header("Limits")]
        [field: SerializeField] public int MaxFrameInstances { get; private set; } = 10000;
        [field: SerializeField] public int MaxFrameTracks { get; private set; } = 16;
        [field: SerializeField] public int MaxChildInherit { get; private set; } = 16;
    }
}