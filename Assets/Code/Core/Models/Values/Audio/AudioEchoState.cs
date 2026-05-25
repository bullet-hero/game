using BH.Core.Models.Interfaces;
using BH.SDK.Models.AudioEffects;

namespace BH.Core.Models.Values.Audio
{
    public struct AudioEchoState : IAudioState
    {
        public float MixLevel;
        public float Delay;
        public float Decay;
        public float MaxChannels;
        public float DryMix;
        public float WetMix;
        
        public AudioEchoState(AudioEcho value)
        {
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