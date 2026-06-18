using UnityEngine;

namespace BH.GameEditor
{
    [CreateAssetMenu(menuName = "Game/Editor/" + nameof(LevelEditorSettings),
        fileName = nameof(LevelEditorSettings))]
    public class LevelEditorSettings : ScriptableObject
    {
        [field: Header("Values Capacity")]
        [field: SerializeField] public int OperationBufferLength { get; private set; } = 128;
        [field: SerializeField] public int OperationPoolCapacity { get; private set; } = 4;
    }
}