using BH.Core;
using BH.Core.Services;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Models.Resources;

namespace BH.GameEditor.Operations.Resources
{
    public class OpLevelAddFontResource : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_add_font_resource";

        private FontResource _resource;
        private RegistryManager _registryManager;

        public void Init(FontResource resource, RegistryManager registryManager)
        {
            _resource = resource;
            _registryManager = registryManager;
        }
        public override void Reset()
        {
            _resource = null;
            _registryManager = null;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            level.Resources.Fonts.Add(_resource.FontResourceId, _resource);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            level.Resources.Fonts.Remove(_resource.FontResourceId);
            _registryManager.RemoveUserFont(_resource.FontResourceId);
        }
    }
}
