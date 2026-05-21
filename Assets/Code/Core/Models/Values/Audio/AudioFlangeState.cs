using BH.SDK.Models.AudioEffects;
using Core.Models.Interfaces;

namespace Core.Models.Values.Audio
{
    public struct AudioFlangeState : IAudioState
    {
        public float MixLevel;
        public float DryMix;
        public float WetMix;
        public float Depth;
        public float Rate;
        
        public AudioFlangeState(AudioFlange value)
        {
            MixLevel = value.MixLevel;
            DryMix = value.DryMix;
            WetMix = value.WetMix;
            Depth = value.Depth;
            Rate = value.Rate;
        }

        public float GetMixLevel() => MixLevel;
    }
}