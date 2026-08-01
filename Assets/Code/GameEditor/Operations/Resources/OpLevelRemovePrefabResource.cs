using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Operations.Resources
{
    // Removing a Prefab resource that's still referenced by one or more placements leaves those
    // placements' already-materialized children exactly as they were (frozen, not deleted) - the
    // same "any object still referencing the removed id is left as-is" behavior
    // LevelThemesService.ReplaceThemeId documents for Theme. PrefabMaterializer.Resync simply no-ops
    // for a PrefabId it can't find in Level.Resources.Prefabs.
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
