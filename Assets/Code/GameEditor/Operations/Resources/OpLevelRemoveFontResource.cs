using BH.Core;
using BH.Core.Services;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Meta;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Models.Resources;
using BH.SDK.Rules;

namespace BH.GameEditor.Operations.Resources
{
    public class OpLevelRemoveFontResource : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_remove_font_resource";

        private FontResourceId _fontResourceId;
        private RegistryManager _registryManager;
        private FontResource _cachedResource;
        private ResourceMeta _cachedRecord;
        private int _recordIndex;

        public void Init(FontResourceId fontResourceId, RegistryManager registryManager)
        {
            _fontResourceId = fontResourceId;
            _registryManager = registryManager;
        }
        public override void Reset()
        {
            _fontResourceId = FontResourceId.Null;
            _registryManager = null;
            _cachedResource = null;
            _cachedRecord = null;
            _recordIndex = -1;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!level.Resources.Fonts.TryGetValue(_fontResourceId, out _cachedResource)) return;

            level.Resources.Fonts.Remove(_fontResourceId);
            _registryManager.RemoveUserFont(_cachedResource.FontResourceId);

            // The licensing record goes with the resource, and is cached because nothing can
            // rebuild it - ResourceMetaSync's own header has the whole reasoning.
            ResourceMetaSync.TryRemove(meta, ResourceType.Font, new TypedResourceId(_fontResourceId),
                out _cachedRecord, out _recordIndex);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (_cachedResource == null) return;
            level.Resources.Fonts.Add(_fontResourceId, _cachedResource);

            ResourceMetaSync.Insert(meta, _recordIndex, _cachedRecord);
        }
    }
}
