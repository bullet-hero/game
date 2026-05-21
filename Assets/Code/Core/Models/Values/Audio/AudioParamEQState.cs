using BH.SDK.Models.AudioEffects;
using Core.Models.Interfaces;

namespace Core.Models.Values.Audio
{
    public struct AudioParamEQState : IAudioState
    {
        public float MixLevel;
        public float CenterFreq;
        public float OctaveRange;
        public float FrequencyGain;
        
        public AudioParamEQState(AudioParamEQ value)
        {
            MixLevel = value.MixLevel;
            CenterFreq = value.CenterFreq;
            OctaveRange = value.OctaveRange;
            FrequencyGain = value.FrequencyGain;
        }

        public float GetMixLevel() => MixLevel;
    }
}