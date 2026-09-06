using BH.Core.Models.Interfaces;
using BH.SDK.Models.AudioEffects;

namespace BH.Core.Models.States
{
    public struct AudioParamEQState : IAudioState
    {
        public float MixLevel;
        public float CenterFreq;
        public float OctaveRange;
        public float FrequencyGain;
        
        // A NULL MODEL IS AN EFFECT THAT IS NOT IN THE CHAIN, and the state it produces is
        // exactly the one an untouched AudioParamEQ produced before it started being born null:
        // AudioRules.MixLevel_Default IS MixLevel_Disabled, so the default instance is the
        // off state, field for field.
        public AudioParamEQState(AudioParamEQ value)
        {
            value ??= new AudioParamEQ();

            MixLevel = value.MixLevel;
            CenterFreq = value.CenterFreq;
            OctaveRange = value.OctaveRange;
            FrequencyGain = value.FrequencyGain;
        }

        public float GetMixLevel() => MixLevel;
    }
}