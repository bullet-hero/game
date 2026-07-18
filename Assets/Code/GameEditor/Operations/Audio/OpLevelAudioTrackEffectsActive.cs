using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models.Audio;

namespace BH.GameEditor.Operations.Audio
{
    /// <summary> LevelTrackEffects.Active - the whole-track effects on/off gate BuildAudioJob reads via AudioInstance.ActiveEffects; must mirror into LevelState too, or the runtime keeps using whatever it was at level load. </summary>
    public class OpLevelAudioTrackEffectsActive : AudioTrackFieldOperation<bool>
    {
        public override string OperationNameKey => "op_level_audio_track_effects_active";

        private bool _previous;

        public override bool ActiveLevel => true;
        protected override bool GetValue(LevelTrack track)
        {
            _previous = track.Effects.Active;
            return _previous;
        }
        protected override void SetValue(LevelTrack track, bool value) => track.Effects.Active = value;

        public override bool ActiveState => true;
        protected override bool GetValue(ref LevelState levelState) => _previous;
        protected override void SetValue(ref LevelState levelState, bool value)
        {
            var instance = levelState.Audio.Instances[AudioId];
            instance.ActiveEffects = value;
            levelState.Audio.Instances[AudioId] = instance;
        }
    }
}
