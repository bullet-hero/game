using BH.Core.Models.Interfaces;
using BH.SDK.Models.AudioEffects;

namespace BH.Core.Models.States
{
    public struct AudioDistortionState : IAudioState
    {
        public float MixLevel;
        public float Level;
        
        // A NULL MODEL IS AN EFFECT THAT IS NOT IN THE CHAIN, and the state it produces is
        // exactly the one an untouched AudioDistortion produced before it started being born null:
        // AudioRules.MixLevel_Default IS MixLevel_Disabled, so the default instance is the
        // off state, field for field.
        public AudioDistortionState(AudioDistortion value)
        {
            value ??= new AudioDistortion();

            MixLevel = value.MixLevel;
            Level = value.Level;
        }

        public float GetMixLevel() => MixLevel;
    }
}