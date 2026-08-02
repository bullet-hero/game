using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Operations.Resources
{
    // The two directly resource-level-editable fields are Name and FrameLength (the template's own
    // authored timeline length, see Prefab.FrameLength's own comment) - the template's Objects/
    // ObjectIdCounter are edited through Prefab Mode's own per-field/per-keyframe operations
    // (scoped via LevelEditorOperation.TargetScope), not through a bulk "update" op.
    public class OpLevelUpdatePrefabResource : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_update_prefab_resource";

        private PrefabId _prefabId;
        private string _newName;
        private int _newFrameLength;
        private string _cachedOldName;
        private int _cachedOldFrameLength;

        public void Init(PrefabId prefabId, string newName, int newFrameLength)
        {
            _prefabId = prefabId;
            _newName = newName;
            _newFrameLength = newFrameLength;
        }
        public override void Reset()
        {
            _prefabId = PrefabId.Null;
            _newName = null;
            _newFrameLength = 0;
            _cachedOldName = null;
            _cachedOldFrameLength = 0;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!level.Resources.Prefabs.TryGetValue(_prefabId, out var prefab)) return;

            _cachedOldName = prefab.Name;
            _cachedOldFrameLength = prefab.FrameLength;
            prefab.Name = _newName;
            prefab.FrameLength = _newFrameLength;
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (_cachedOldName == null) return;
            if (!level.Resources.Prefabs.TryGetValue(_prefabId, out var prefab)) return;

            prefab.Name = _cachedOldName;
            prefab.FrameLength = _cachedOldFrameLength;
        }
    }
}
