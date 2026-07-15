using BH.Core;
using BH.Core.Services;
using BH.GameEditor.Base;
using BH.SDK.Models;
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
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var index = level.Resources.Fonts.FindIndex(r => r.FontResourceId == _fontResourceId);
            if (index < 0) return;

            _cachedResource = level.Resources.Fonts[index];
            level.Resources.Fonts.RemoveAt(index);
            _registryManager.RemoveUserFont(_cachedResource.FontResourceId);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (_cachedResource == null) return;
            level.Resources.Fonts.Add(_cachedResource);
        }
    }
}
