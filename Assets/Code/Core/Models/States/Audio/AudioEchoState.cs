using BH.Core.Models.Interfaces;
using BH.SDK.Models.AudioEffects;

namespace BH.Core.Models.States
{
    public struct AudioEchoState : IAudioState
    {
        public float MixLevel;
        public float Delay;
        public float Decay;
        public float MaxChannels;
        public float DryMix;
        public float WetMix;
        
        // A NULL MODEL IS AN EFFECT THAT IS NOT IN THE CHAIN, and the state it produces is
        // exactly the one an untouched AudioEcho produced before it started being born null:
        // AudioRules.MixLevel_Default IS MixLevel_Disabled, so the default instance is the
        // off state, field for field.
        public AudioEchoState(AudioEcho value)
        {
            value ??= new AudioEcho();

            MixLevel = value.MixLevel;
            Delay = value.Delay;
            Decay = value.Decay;
            MaxChannels = value.MaxChannels;
            DryMix = value.DryMix;
            WetMix = value.WetMix;
        }

        public float GetMixLevel() => MixLevel;
    }
}