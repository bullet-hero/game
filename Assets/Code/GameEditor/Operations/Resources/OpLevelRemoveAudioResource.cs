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
    public class OpLevelRemoveAudioResource : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_remove_audio_resource";

        private AudioResourceId _audioResourceId;
        private RegistryManager _registryManager;
        private AudioResource _cachedResource;
        private ResourceMeta _cachedRecord;
        private int _recordIndex;

        public void Init(AudioResourceId audioResourceId, RegistryManager registryManager)
        {
            _audioResourceId = audioResourceId;
            _registryManager = registryManager;
        }

        public override void Reset()
        {
            _audioResourceId = AudioResourceId.Null;
            _registryManager = null;
            _cachedResource = null;
            _cachedRecord = null;
            _recordIndex = -1;
        }

        // The licensing record goes with the resource - see ResourceMetaSync's own header for why it
        // stopped outliving one. It is cached rather than rebuilt because nothing can rebuild it:
        // the authors, the url and the license were typed by hand, and the content hash was taken at
        // import from bytes this operation does not have.
        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!level.Resources.Audios.TryGetValue(_audioResourceId, out _cachedResource)) return;

            level.Resources.Audios.Remove(_audioResourceId);
            _registryManager.RemoveUserAudio(_cachedResource.AudioResourceId);

            ResourceMetaSync.TryRemove(meta, ResourceType.Audio, new TypedResourceId(_audioResourceId),
                out _cachedRecord, out _recordIndex);
        }

        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (_cachedResource == null) return;
            level.Resources.Audios.Add(_audioResourceId, _cachedResource);

            ResourceMetaSync.Insert(meta, _recordIndex, _cachedRecord);
        }
    }
}