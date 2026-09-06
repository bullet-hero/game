using BH.Core.Models.Interfaces;
using BH.SDK.Models.AudioEffects;

namespace BH.Core.Models.States
{
    public struct AudioHighpassState : IAudioState
    {
        public float MixLevel;
        public float CutoffFreq;
        
        // A NULL MODEL IS AN EFFECT THAT IS NOT IN THE CHAIN, and the state it produces is
        // exactly the one an untouched AudioHighpass produced before it started being born null:
        // AudioRules.MixLevel_Default IS MixLevel_Disabled, so the default instance is the
        // off state, field for field.
        public AudioHighpassState(AudioHighpass value)
        {
            value ??= new AudioHighpass();

            MixLevel = value.MixLevel;
            CutoffFreq = value.CutoffFreq;
        }

        public float GetMixLevel() => MixLevel;
    }
}