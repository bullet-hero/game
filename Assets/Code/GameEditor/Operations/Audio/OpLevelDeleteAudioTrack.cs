using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Operations.Audio
{
    /// <summary>
    /// Deletes one LevelTrack by AudioId - the audio-domain counterpart of OpLevelDeleteObject.
    /// Level.Audio.Tracks is a Dictionary&lt;AudioId, LevelTrack&gt;, so Redo/Undo just add/remove
    /// by key, same as OpLevelDeleteObject on Level.Game.Objects.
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
            StateBuilder.AddAudioTrack(_cachedTrack, ref levelState, level.Settings.Framerate);
        }
    }
}
