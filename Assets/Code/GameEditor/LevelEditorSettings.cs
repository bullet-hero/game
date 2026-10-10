using UnityEngine;

namespace BH.GameEditor
{
    [CreateAssetMenu(menuName = "Game/Editor/" + nameof(LevelEditorSettings),
        fileName = nameof(LevelEditorSettings))]
    public class LevelEditorSettings : ScriptableObject
    {
        [Header("Values Capacity")] [SerializeField]
        private int _operationBufferLength = 128;

        public int OperationBufferLength => _operationBufferLength;
        [SerializeField] private int _operationPoolCapacity = 4;
        public int OperationPoolCapacity => _operationPoolCapacity;

        // HistoryObjects and HistoryLength are the author's (UserSettings.GameEditor.Savings,
        // HistoryBudgetPlanner); this asset keeps only the two POOL sizes (allocation reserves).
        // Docs/Issues/EDITOR_SETTINGS_HISTORY.md

    }
}