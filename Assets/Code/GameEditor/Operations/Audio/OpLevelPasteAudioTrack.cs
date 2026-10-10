using BH.Core;
using BH.Core.Utils;
using BH.GameEditor.Base;
using BH.GameEditor.Values;
using BH.SDK.Models;
using BH.SDK.Models.Audio;

namespace BH.GameEditor.Operations.Audio
{
    // Audio twin of OpLevelPasteObjects (OpLevelCreateAudioTrack builds a blank track, it cannot take an
    // existing one). A copy keeps its authored lane and moves off it only when occupied where it lands
    // (FindFreeAudioLayer).

    /// <summary>
    /// Inserts a copy of a clipboard's audio track, shifted by the requested number of frames.
    /// Undo removes exactly what it added.
    /// </summary>
    public class OpLevelPasteAudioTrack : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_paste_audio_track";

        private LevelTrack _source;
        private int _frameOffset;

        // Same "mint once, replay forever" contract every create-shaped operation here follows: the
        // AudioId handed out on the first Redo is this track's identity from then on.
        private OperationValueCached<LevelTrack> _trackCache;

        public void Init(LevelTrack source, int frameOffset)
        {
            _source = source;
            _frameOffset = frameOffset;
        }

        public override void Reset()
        {
            _source = null;
            _frameOffset = 0;
            _trackCache.Reset();
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var framerate = level.Settings.Fps;

            LevelTrack track;
            if (_trackCache.Initialized)
            {
                track = _trackCache.Get();
            }
            else
            {
                if (_source == null) return;

                track = _source.Copy();
                track.AudioId = level.Settings.GetNextAudioId();

                // The object half of this does the same, and for the same reason - see
                // NameIdSuffix: the digits after the last underscore are the track's own id, and a
                // copy that keeps them names the track it was made from.
                track.Name = NameIdSuffix.Rewrite(track.Name, track.AudioId.value);

                track.Span = track.Span.Shifted(_frameOffset);
                track.AudioLayer = OpLevelCreateAudioTrack.FindFreeAudioLayer(
                    level.Audio, track.Span, track.AudioLayer);
            }

            _trackCache.Set(track);
            level.Audio.Tracks.Add(track.AudioId, track);
            StateBuilder.AddAudioTrack(track, ref levelState, framerate);
        }

        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!_trackCache.Initialized) return;

            var track = _trackCache.Get();
            level.Audio.Tracks.Remove(track.AudioId);
            StateBuilder.RemoveAudioTrack(track.AudioId, ref levelState);
        }
    }
}