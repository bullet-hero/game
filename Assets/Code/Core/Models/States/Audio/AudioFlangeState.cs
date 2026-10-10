using BH.Core.Models.Interfaces;
using BH.SDK.Models.AudioEffects;

namespace BH.Core.Models.States
{
    public struct AudioFlangeState : IAudioState
    {
        public float MixLevel;
        public float DryMix;
        public float WetMix;
        public float Depth;
        public float Rate;
        
        // A null model is an effect not in the chain: AudioRules.MixLevel_Default IS MixLevel_Disabled,
        // so the default instance is the off state, field for field.
        public AudioFlangeState(AudioFlange value)
        {
            value ??= new AudioFlange();

            MixLevel = value.MixLevel;
            DryMix = value.DryMix;
            WetMix = value.WetMix;
            Depth = value.Depth;
            Rate = value.Rate;
        }

        public float GetMixLevel() => MixLevel;
    }
}