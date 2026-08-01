using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Objects;

namespace BH.GameEditor.Operations.Resources
{
    // No LevelState side-channel to keep in sync (unlike Theme/Collider/Effect) - a Prefab RESOURCE
    // entry has no runtime representation of its own; only placed instances' materialized children
    // do, via BH.Core.Services.PrefabMaterializer, which reads Level.Resources.Prefabs directly.
    public class OpLevelAddPrefabResource : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_add_prefab_resource";

        private Prefab _prefab;

        public void Init(Prefab prefab) => _prefab = prefab;
        public override void Reset() => _prefab = null;

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            level.Resources.Prefabs.Add(_prefab.PrefabId, _prefab);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            level.Resources.Prefabs.Remove(_prefab.PrefabId);
        }
    }
}
