using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Operations.Resources
{
    // The only directly resource-level-editable field is Name - the template's Objects/
    // ObjectIdCounter are edited through Prefab Mode's own per-field/per-keyframe operations
    // (scoped via LevelEditorOperation.TargetScope), not through a bulk "update" op.
    public class OpLevelUpdatePrefabResource : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_update_prefab_resource";

        private PrefabId _prefabId;
        private string _newName;
        private string _cachedOldName;

        public void Init(PrefabId prefabId, string newName)
        {
            _prefabId = prefabId;
            _newName = newName;
        }
        public override void Reset()
        {
            _prefabId = PrefabId.Null;
            _newName = null;
            _cachedOldName = null;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!level.Resources.Prefabs.TryGetValue(_prefabId, out var prefab)) return;

            _cachedOldName = prefab.Name;
            prefab.Name = _newName;
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (_cachedOldName == null) return;
            if (!level.Resources.Prefabs.TryGetValue(_prefabId, out var prefab)) return;

            prefab.Name = _cachedOldName;
        }
    }
}
