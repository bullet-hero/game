using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Operations.Resources
{
    // The two directly resource-level-editable fields are Name and FrameDuration (the template's own
    // authored timeline length, see Prefab.FrameDuration's own comment) - the template's Objects/
    // ObjectIdCounter are edited through Prefab Mode's own per-field/per-keyframe operations
    // (scoped via LevelEditorOperation.TargetScope), not through a bulk "update" op.
    public class OpLevelUpdatePrefabResource : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_update_prefab_resource";

        private PrefabId _prefabId;
        private string _newName;
        private int _newFrameDuration;
        private string _cachedOldName;
        private int _cachedOldFrameDuration;

        public void Init(PrefabId prefabId, string newName, int newFrameDuration)
        {
            _prefabId = prefabId;
            _newName = newName;
            _newFrameDuration = newFrameDuration;
        }
        public override void Reset()
        {
            _prefabId = PrefabId.Null;
            _newName = null;
            _newFrameDuration = 0;
            _cachedOldName = null;
            _cachedOldFrameDuration = 0;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!level.Resources.Prefabs.TryGetValue(_prefabId, out var prefab)) return;

            _cachedOldName = prefab.Name;
            _cachedOldFrameDuration = prefab.FrameDuration;
            prefab.Name = _newName;
            prefab.FrameDuration = _newFrameDuration;
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (_cachedOldName == null) return;
            if (!level.Resources.Prefabs.TryGetValue(_prefabId, out var prefab)) return;

            prefab.Name = _cachedOldName;
            prefab.FrameDuration = _cachedOldFrameDuration;
        }
    }
}
