using BH.Core.Models.Interfaces;
using BH.SDK.Models.AudioEffects;

namespace BH.Core.Models.Values.Audio
{
    public struct AudioPitchShifterState : IAudioState
    {
        public float MixLevel;
        public float Pitch;
        public float FFTSize;
        public float Overlap;
        public float MaxChannels;
        
        public AudioPitchShifterState(AudioPitchShifter value)
        {
            MixLevel = value.MixLevel;
            Pitch = value.Pitch;
            FFTSize = value.FFTSize;
            Overlap = value.Overlap;
            MaxChannels = value.MaxChannels;
        }

        public float GetMixLevel() => MixLevel;
    }
}