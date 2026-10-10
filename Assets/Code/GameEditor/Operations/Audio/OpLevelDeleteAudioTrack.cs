using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Operations.Audio
{
    /// <summary>
    /// Deletes one LevelTrack by AudioId (OpLevelDeleteObject's audio counterpart); Redo/Undo add/remove by
    /// key.
    /// </summary>
    public class OpLevelDeleteAudioTrack : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_delete_audio_track";

        public AudioId AudioId { get; private set; } = AudioId.Null;

        private LevelTrack _cachedTrack;

        public void Init(AudioId audioId) => AudioId = audioId;
        public override void Reset()
        {
            AudioId = AudioId.Null;
            _cachedTrack = null;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            _cachedTrack = level.Audio.Tracks[AudioId];
            level.Audio.Tracks.Remove(AudioId);
            StateBuilder.RemoveAudioTrack(AudioId, ref levelState);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            level.Audio.Tracks.Add(AudioId, _cachedTrack);
            StateBuilder.AddAudioTrack(_cachedTrack, ref levelState, level.Settings.Fps);
        }
    }
}
