using BH.Core;
using BH.Core.Models.States;
using BH.GameEditor.Base;
using BH.SDK.Models.Audio;
using BH.SDK.Models.AudioEffects;

namespace BH.GameEditor.Operations.Audio
{
    /// <summary>
    /// One operation for the whole Lowpass group (all its fields commit together), same
    /// granularity EffectObject's Shape/Angle/Scale/Color groups use - not one op per sub-field
    /// like Config/Core/Forces. State-side Undo cache reuses the Level-side GetValue's cached
    /// value instead of reconstructing an AudioLowpass back out of AudioLowpassState (Level and
    /// LevelState are always kept in sync together, so there's nothing new to read there) - same
    /// convention OpLevelObjectStartFrame's GetValue(ref LevelState) uses.
    /// </summary>
    public class OpLevelAudioTrackLowpass : AudioTrackFieldOperation<AudioLowpass>
    {
        public override string OperationNameKey => "op_level_audio_track_lowpass";

        private AudioLowpass _previous;

        public override bool ActiveLevel => true;
        protected override AudioLowpass GetValue(LevelTrack track)
        {
            _previous = track.Effects.Lowpass;
            return _previous;
        }
        protected override void SetValue(LevelTrack track, AudioLowpass value) => track.Effects.Lowpass = value;

        public override bool ActiveState => true;
        protected override AudioLowpass GetValue(ref LevelState levelState) => _previous;
        protected override void SetValue(ref LevelState levelState, AudioLowpass value)
            => levelState.Audio.LowpassEffects[AudioId] = new AudioLowpassState(value);
    }
}
