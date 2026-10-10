using BH.Core.Models.Interfaces;
using BH.SDK.Models.AudioEffects;

namespace BH.Core.Models.States
{
    public struct AudioChorusState : IAudioState
    {
        public float MixLevel;
        public float DryMix;
        public float WetMixTap1;
        public float WetMixTap2;
        public float WetMixTap3;
        public float Delay;
        public float Rate;
        public float Depth;
        public float Feedback;
        
        // A null model is an effect not in the chain: AudioRules.MixLevel_Default IS MixLevel_Disabled,
        // so the default instance is the off state, field for field.
        public AudioChorusState(AudioChorus value)
        {
            value ??= new AudioChorus();

            MixLevel = value.MixLevel;
            DryMix = value.DryMix;
            WetMixTap1 = value.WetMixTap1;
            WetMixTap2 = value.WetMixTap2;
            WetMixTap3 = value.WetMixTap3;
            Delay = value.Delay;
            Rate = value.Rate;
            Depth = value.Depth;
            Feedback = value.Feedback;
        }

        public float GetMixLevel() => MixLevel;
    }
}