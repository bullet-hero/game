using BH.Core;
using BH.Core.Services;
using BH.GameEditor.Base;
using BH.SDK.Models;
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
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var index = level.Resources.Audios.FindIndex(resource => resource.AudioResourceId == _audioResourceId);
            if (index < 0) return;

            _cachedResource = level.Resources.Audios[index];
            level.Resources.Audios.RemoveAt(index);
            _registryManager.RemoveUserAudio(_cachedResource.AudioResourceId);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (_cachedResource == null) return;
            level.Resources.Audios.Add(_cachedResource);
        }
    }
}
