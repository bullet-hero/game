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
        
        // A NULL MODEL IS AN EFFECT THAT IS NOT IN THE CHAIN, and the state it produces is
        // exactly the one an untouched AudioPitchShifter produced before it started being born null:
        // AudioRules.MixLevel_Default IS MixLevel_Disabled, so the default instance is the
        // off state, field for field.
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