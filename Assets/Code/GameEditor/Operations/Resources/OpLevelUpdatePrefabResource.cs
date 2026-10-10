using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Utils;

namespace BH.GameEditor.Operations.Resources
{
    // Directly editable: the root's Name and its span DURATION (the template's whole timeline, Prefab.Root);
    // Objects go through Prefab Mode operations. Neither is propagated here: ApplyRoot does it, reached via
    // IPrefabTargetedOperation, since a second implementation would drift from what a LOAD does.
    public class OpLevelUpdatePrefabResource : LevelEditorOperation, IPrefabTargetedOperation
    {
        public override string OperationNameKey => "op_level_update_prefab_resource";

        /// <summary> The template this edits - what LevelEditor resyncs afterwards. </summary>
        public PrefabId TargetPrefabId => _prefabId;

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

            _cachedOldName = prefab.Root.Name;
            _cachedOldFrameDuration = prefab.Root.Span.FrameDuration;
            prefab.Root.Name = _newName;
            PrefabRootUtils.SetTemplateLength(prefab, _newFrameDuration);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (_cachedOldName == null) return;
            if (!level.Resources.Prefabs.TryGetValue(_prefabId, out var prefab)) return;

            prefab.Root.Name = _cachedOldName;
            PrefabRootUtils.SetTemplateLength(prefab, _cachedOldFrameDuration);
        }
    }
}
