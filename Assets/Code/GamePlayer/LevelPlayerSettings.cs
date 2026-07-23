using UnityEngine;

namespace BH.GamePlayer
{
    [CreateAssetMenu(menuName = "Game/Player/" + nameof(LevelPlayerSettings),
        fileName = nameof(LevelPlayerSettings))]
    public class LevelPlayerSettings : ScriptableObject
    {
        [field: Header("Limits")]
        [field: SerializeField]
        public int MaxFrameInstances { get; private set; } = 2048;

        [field: SerializeField] public int MaxFrameTracks { get; private set; } = 16;
        [field: SerializeField] public int MaxChildInherit { get; private set; } = 16;
    }
}