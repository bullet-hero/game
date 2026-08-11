using BH.Core;
using BH.Core.Services;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Models.Resources;
using BH.SDK.Rules;

namespace BH.GameEditor.Operations.Resources
{
    public class OpLevelRemoveTextureResource : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_remove_texture_resource";

        private TextureResourceId _textureResourceId;
        private RegistryManager _registryManager;
        private TextureResource _cachedResource;

        public void Init(TextureResourceId textureResourceId, RegistryManager registryManager)
        {
            _textureResourceId = textureResourceId;
            _registryManager = registryManager;
        }
        public override void Reset()
        {
            _textureResourceId = TextureResourceId.Null;
            _registryManager = null;
            _cachedResource = null;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!level.Resources.Textures.TryGetValue(_textureResourceId, out _cachedResource)) return;

            level.Resources.Textures.Remove(_textureResourceId);
            _registryManager.RemoveUserTexture(_cachedResource.TextureResourceId); // covers both first Redo and redo-after-undo
            levelState.ShapeInstances.RemoveTexture(_cachedResource.TextureResourceId);
            // Objects still pointing at the removed texture lose the entry their Auto verdict was
            // resolved from, so they have to be re-resolved rather than left on their old path.
            ShapeVerdictResync.ResyncAll(level.Game, ref levelState);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (_cachedResource == null) return;

            level.Resources.Textures.Add(_textureResourceId, _cachedResource);
            // NOTE: does not reload into RegistryManager — reloading is async and Undo must stay
            // synchronous. Use Reimport to actually get it back into memory after undoing this.
            // Symmetric with Redo, and it is the state right after this Undo that has to be right:
            // the texture's opacity entry is still gone, so the objects on it stay transparent
            // until Reimport puts it back and resyncs them again (see LevelResourcesService).
            ShapeVerdictResync.ResyncAll(level.Game, ref levelState);
        }
    }
}
