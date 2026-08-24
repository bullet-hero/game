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

        // ONE NUMBER FOR THE WHOLE TREE, and larger than the 128 the two ring buffers used to share,
        // because an abandoned branch is now kept rather than released - branches multiply nodes, and
        // spending the old budget on them would silently shorten how far Ctrl+Z reaches.

        /// <summary> How many operations the session's history tree holds before it evicts - see
        /// <see cref="Services.OperationGraph"/>. </summary>
        [SerializeField] private int _operationGraphLength = 512;

        public int OperationGraphLength => _operationGraphLength;
    }
}