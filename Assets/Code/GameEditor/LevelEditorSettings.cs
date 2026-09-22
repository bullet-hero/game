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

        // How many OBJECTS that history may hold is the author's too, and it lives beside the node
        // count for the same reason - UserSettings.GameEditor.Savings.HistoryObjects, resolved per
        // device by Core's HistoryBudgetPlanner. It was briefly a serialized field here, on the
        // grounds that it is a reserve rather than a preference; it is not, because its whole point
        // is that a phone and a desktop want different answers and only the file can carry that.

        // How long the history tree is used to be here too, as ONE NUMBER FOR THE WHOLE TREE. It is
        // still one number, but it is the AUTHOR's now - UserSettings.GameEditor.Savings
        // .HistoryLength, beside the autosave count, since the two answer the same question from two
        // directions: how much work is this person willing to lose, paid for in memory here and in
        // disk there. See docs/issues/EDITOR_SETTINGS_HISTORY.md.
        //
        // What is left in this asset is the two POOL sizes, which are reserves rather than
        // preferences: they decide how much is allocated up front, never how far Ctrl+Z reaches.
        //
        // WHAT A NEW OBJECT MEASURES was briefly here too and does not belong: it is the author's
        // own starting point, remembered per device like every other editor preference, so it lives
        // in UserSettings.GameEditor.Creation. Operations reach it through Settings, injected by
        // OperationPool alongside StateBuilder.
    }
}