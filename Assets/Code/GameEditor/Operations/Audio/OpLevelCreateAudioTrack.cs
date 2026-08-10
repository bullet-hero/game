using BH.Core;
using BH.GameEditor.Base;
using BH.GameEditor.Values;
using BH.SDK.Models;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Rules;
using BH.Shared.Utils;

namespace BH.GameEditor.Operations.Audio
{
    /// <summary>
    /// Creates a new blank LevelTrack (AudioResourceId.Null, no sound assigned yet - same
    /// "structurally valid but content-empty" convention as CreateObjectOperation's leaves, e.g.
    /// OpLevelCreateTextureObject leaves TextureResourceId to its own default). Not a
    /// CreateObjectOperation&lt;TObject&gt; - LevelTrack isn't a RectObject (no ObjectId/parenting),
    /// and its persisted storage is Level.Audio.Tracks (a Dictionary&lt;AudioId, LevelTrack&gt;),
    /// so Redo/Undo add/remove by key like any other resource dictionary.
    /// </summary>
    public class OpLevelCreateAudioTrack : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_create_audio_track";

        public const float SecondsExists = 1f;

        private int _startFrame;
        private int _layer;

        private OperationValueCached<LevelTrack> _trackCache;

        public void Init(int startFrame, int layer)
        {
            _startFrame = startFrame;
            _layer = layer;
        }
        public override void Reset()
        {
            _startFrame = 0;
            _layer = AudioRules.MinAudioLayer;
            _trackCache.Reset();
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var framerate = level.Settings.Framerate;

            LevelTrack track;
            if (_trackCache.Initialized)
            {
                track = _trackCache.Get();
            }
            else
            {
                // SecondsExists is a DURATION, so it becomes one directly - see
                // CreateObjectOperation for why the old clamp against the level's own length is
                // gone.
                var frameDuration = FrameUtils.ToFrame(SecondsExists, framerate);
                var audioId = level.Settings.GetNextAudioId();

                track = new LevelTrack(audioId, AudioResourceId.Null, new FrameSpan(_startFrame, frameDuration),
                    AudioRules.OffsetTimeDefault, AudioRules.SpeedDefault, _layer, string.Empty, new LevelTrackEffects());
            }

            _trackCache.Set(track);
            level.Audio.Tracks.Add(track.AudioId, track);
            StateBuilder.AddAudioTrack(track, ref levelState, framerate);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var track = _trackCache.Get();
            level.Audio.Tracks.Remove(track.AudioId);
            StateBuilder.RemoveAudioTrack(track.AudioId, ref levelState);
        }
    }
}
