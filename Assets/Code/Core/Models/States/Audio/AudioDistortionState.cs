using BH.Core.Models.Interfaces;
using BH.SDK.Models.AudioEffects;

namespace BH.Core.Models.States
{
    public struct AudioDistortionState : IAudioState
    {
        public float MixLevel;
        public float Level;
        
        // A null model is an effect not in the chain: AudioRules.MixLevel_Default IS MixLevel_Disabled,
        // so the default instance is the off state, field for field.
        public AudioDistortionState(AudioDistortion value)
        {
            value ??= new AudioDistortion();

            MixLevel = value.MixLevel;
            Level = value.Level;
        }

        public float GetMixLevel() => MixLevel;
    }
}