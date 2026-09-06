using BH.Core.Models.Interfaces;
using BH.SDK.Models.AudioEffects;

namespace BH.Core.Models.States
{
    public struct AudioNormalizeState : IAudioState
    {
        public float MixLevel;
        public float FadeInTime;
        public float LowestVolume;
        public float MaximumAmp;
        
        // A NULL MODEL IS AN EFFECT THAT IS NOT IN THE CHAIN, and the state it produces is
        // exactly the one an untouched AudioNormalize produced before it started being born null:
        // AudioRules.MixLevel_Default IS MixLevel_Disabled, so the default instance is the
        // off state, field for field.
        public AudioNormalizeState(AudioNormalize value)
        {
            value ??= new AudioNormalize();

            MixLevel = value.MixLevel;
            FadeInTime = value.FadeInTime;
            LowestVolume = value.LowestVolume;
            MaximumAmp = value.MaxAmp;
        }

        public float GetMixLevel() => MixLevel;
    }
}