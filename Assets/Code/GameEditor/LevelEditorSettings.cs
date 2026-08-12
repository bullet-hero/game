using UnityEngine;

namespace BH.GameEditor
{
    [CreateAssetMenu(menuName = "Game/Editor/" + nameof(LevelEditorSettings),
        fileName = nameof(LevelEditorSettings))]
    public class LevelEditorSettings : ScriptableObject
    {
        [Header("Values Capacity")]
        [SerializeField] private int _operationBufferLength = 128;
        public int OperationBufferLength => _operationBufferLength;
        [SerializeField] private int _operationPoolCapacity = 4;
        public int OperationPoolCapacity => _operationPoolCapacity;
    }
}