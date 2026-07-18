using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Operations.Audio
{
    /// <summary>
    /// Deletes one LevelTrack by AudioId - the audio-domain counterpart of OpLevelDeleteObject.
    /// Not keyed by a Dictionary like RectObject (Level.Audio.Tracks is a List), so Redo finds the
    /// track by linear scan (same helper shape as OpLevelAudioTrackMove.FindTrack) instead of an
    /// indexer lookup; Undo just re-adds the cached instance, list position doesn't matter since
    /// nothing indexes Tracks by position.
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
            _cachedTrack = FindTrack(level, AudioId);
            level.Audio.Tracks.Remove(_cachedTrack);
            StateBuilder.RemoveAudioTrack(AudioId, ref levelState);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            level.Audio.Tracks.Add(_cachedTrack);
            StateBuilder.AddAudioTrack(_cachedTrack, ref levelState, level.Settings.Framerate);
        }

        private static LevelTrack FindTrack(Level level, AudioId audioId)
        {
            var tracks = level.Audio.Tracks;
            for (var i = 0; i < tracks.Count; i++)
                if (tracks[i].AudioId == audioId)
                    return tracks[i];
            return null;
        }
    }
}
