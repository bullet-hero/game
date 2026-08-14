using BH.Core;
using BH.Core.Services;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Models.Resources;

namespace BH.GameEditor.Operations.Resources
{
    public class OpLevelAddAudioResource : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_add_audio_resource";

        private AudioResource _resource;
        private RegistryManager _registryManager;
        private string _contentHash;
        private bool _createdRecord;
        private bool _addedHash;

        public void Init(AudioResource resource, RegistryManager registryManager,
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
            level.Resources.Audios.Add(_resource.AudioResourceId, _resource);

            var record = ResourceMetaSync.Ensure(meta, ResourceType.Audio,
                new TypedResourceId(_resource.AudioResourceId), out _createdRecord);
            _addedHash = ResourceMetaSync.AddHash(record, _contentHash);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            level.Resources.Audios.Remove(_resource.AudioResourceId);
            _registryManager.RemoveUserAudio(_resource.AudioResourceId);

            var resourceId = new TypedResourceId(_resource.AudioResourceId);
            if (_createdRecord) ResourceMetaSync.Remove(meta, ResourceType.Audio, resourceId);
            else if (_addedHash && ResourceMetaSync.TryFind(meta, ResourceType.Audio, resourceId, out var record))
                ResourceMetaSync.RemoveHash(record, _contentHash);
        }
    }
}
