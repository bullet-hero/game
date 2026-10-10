using BH.Core.Models.Interfaces;
using BH.SDK.Models.AudioEffects;

namespace BH.Core.Models.States
{
    public struct AudioPitchShifterState : IAudioState
    {
        public float MixLevel;
        public float Pitch;
        public float FFTSize;
        public float Overlap;
        public float MaxChannels;
        
        // A null model is an effect not in the chain: AudioRules.MixLevel_Default IS MixLevel_Disabled,
        // so the default instance is the off state, field for field.
        public AudioPitchShifterState(AudioPitchShifter value)
        {
            value ??= new AudioPitchShifter();

            MixLevel = value.MixLevel;
            Pitch = value.Pitch;
            FFTSize = value.FFTSize;
            Overlap = value.Overlap;
            MaxChannels = value.MaxChannels;
        }

        public float GetMixLevel() => MixLevel;
    }
}