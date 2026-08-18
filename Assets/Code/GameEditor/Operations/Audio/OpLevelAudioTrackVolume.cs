using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models.Audio;

namespace BH.GameEditor.Operations.Audio
{
    /// <summary> Sets a track's own constant level, the one multiplied into its keyframed volume -
    /// see LevelTrack.Volume. </summary>
    public class OpLevelAudioTrackVolume : AudioTrackFieldOperation<float>
    {
        public override string OperationNameKey => "op_level_audio_track_volume";

        private float _previous;

        public override bool ActiveLevel => true;
        protected override float GetValue(LevelTrack track)
        {
            _previous = track.Volume;
            return _previous;
        }
        protected override void SetValue(LevelTrack track, float value) => track.Volume = value;

        // The native side carries the fader too, so an edit is heard without a resimulate: the very
        // next BuildAudioJob multiplies the new value into that frame's keyframed volume.
        public override bool ActiveState => true;
        protected override float GetValue(ref LevelState levelState) => _previous;
        protected override void SetValue(ref LevelState levelState, float value)
        {
            var instance = levelState.Audio.Instances[AudioId];
            instance.Volume = value;
            levelState.Audio.Instances[AudioId] = instance;
        }
    }
}
