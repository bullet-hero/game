using BH.Core;
using BH.Core.Services;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Enum.Resources;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Models.Resources;

namespace BH.GameEditor.Operations.Resources
{
    public class OpLevelAddTextureResource : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_add_texture_resource";

        private TextureResource _resource;
        private RegistryManager _registryManager;
        private string _contentHash;
        private bool _createdRecord;
        private bool _addedHash;

        public void Init(TextureResource resource, RegistryManager registryManager,
            string contentHash = null)
        {
            _resource = resource;
            _registryManager = registryManager;
            _contentHash = contentHash;
        }
        public override void Reset()
        {
            _resource = null;
            _registryManager = null;
            _contentHash = null;
            _createdRecord = false;
            _addedHash = false;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            // The runtime load/registration already happened via RegistryManager.AddUserTexture
            // BEFORE this operation was created (see LevelResourcesService.AddTexture) — loading
            // is async and this must stay synchronous, so the first Redo only records it in the
            // persisted list and mirrors it into levelState.ShapeInstances (material/UV lookup
            // used by BuildInstancesJob — without this, assigning the new texture to an object
            // throws a NativeHashMap KeyNotPresent on the next frame). A Redo after an Undo
            // (re-adding) does NOT reload it into memory — use the Reimport button to recover if
            // that specific sequence happens.
            level.Resources.Textures.Add(_resource.TextureResourceId, _resource);
            levelState.ShapeInstances.AddTexture(_resource.TextureResourceId, _registryManager.Textures,
                _registryManager.ShapeMeshes);

            // A texture's own opacity feeds the Auto shader verdict, and this pair adds/removes the
            // entry that answers it. Redo's walk is very nearly a no-op - nothing references a
            // brand-new resource yet - but Undo's is not, and keeping the two symmetric is what
            // stops a redo-after-undo from leaving half the objects on the wrong render path.
            ShapeVerdictResync.ResyncAll(level.Game, ref levelState);

            var record = ResourceMetaSync.Ensure(meta, ResourceType.Texture,
                new TypedResourceId(_resource.TextureResourceId), out _createdRecord);
            _addedHash = ResourceMetaSync.AddHash(record, _contentHash);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            level.Resources.Textures.Remove(_resource.TextureResourceId);
            _registryManager.RemoveUserTexture(_resource.TextureResourceId); // always synchronous, safe here
            levelState.ShapeInstances.RemoveTexture(_resource.TextureResourceId);
            ShapeVerdictResync.ResyncAll(level.Game, ref levelState);

            var resourceId = new TypedResourceId(_resource.TextureResourceId);
            if (_createdRecord) ResourceMetaSync.Remove(meta, ResourceType.Texture, resourceId);
            else if (_addedHash && ResourceMetaSync.TryFind(meta, ResourceType.Texture, resourceId, out var record))
                ResourceMetaSync.RemoveHash(record, _contentHash);
        }
    }
}
