using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Operations.Resources
{
    // Removing a Prefab still used by placements leaves their materialized children as they were (frozen),
    // like LevelThemesService.ReplaceThemeId; Resync no-ops for an unknown PrefabId.
    public class OpLevelRemovePrefabResource : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_remove_prefab_resource";

        private PrefabId _prefabId;
        private Prefab _cachedPrefab;

        public void Init(PrefabId prefabId) => _prefabId = prefabId;
        public override void Reset()
        {
            _prefabId = PrefabId.Null;
            _cachedPrefab = null;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!level.Resources.Prefabs.TryGetValue(_prefabId, out var prefab)) return;

            _cachedPrefab = prefab;
            level.Resources.Prefabs.Remove(_prefabId);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (_cachedPrefab == null) return;

            level.Resources.Prefabs.Add(_prefabId, _cachedPrefab);
        }
    }
}
