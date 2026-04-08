using UnityEngine;

namespace BH.Player
{
    [CreateAssetMenu(menuName = "Player/" + nameof(LevelPlayerSettings),
        fileName = nameof(LevelPlayerSettings))]
    public class LevelPlayerSettings : ScriptableObject
    {
        [field: Header("Resources")]
        [field: SerializeField] public Material TextureMaterial { get; private set; }
        [field: SerializeField] public Mesh TextureMesh { get; private set; }

        /// <summary> Max instances in frame </summary>
        [field: Header("Limits")]
        [field: SerializeField] public int MaxFrameInstances { get; private set; } = 10000;
    }
}