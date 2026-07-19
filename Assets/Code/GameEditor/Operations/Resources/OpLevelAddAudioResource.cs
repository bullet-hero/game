using BH.Core;
using BH.Core.Services;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Models.Resources;

namespace BH.GameEditor.Operations.Resources
{
    public class OpLevelAddAudioResource : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_add_audio_resource";

        private AudioResource _resource;
        private RegistryManager _registryManager;

        public void Init(AudioResource resource, RegistryManager registryManager)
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
            level.Resources.Audios.Add(_resource.AudioResourceId, _resource);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            level.Resources.Audios.Remove(_resource.AudioResourceId);
            _registryManager.RemoveUserAudio(_resource.AudioResourceId);
        }
    }
}
