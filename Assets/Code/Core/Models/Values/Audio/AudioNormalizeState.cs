using BH.Core.Models.Interfaces;
using BH.SDK.Models.AudioEffects;

namespace BH.Core.Models.Values.Audio
{
    public struct AudioNormalizeState : IAudioState
    {
        public float MixLevel;
        public float FadeInTime;
        public float LowestVolume;
        public float MaximumAmp;
        
        public AudioNormalizeState(AudioNormalize value)
        {
            MixLevel = value.MixLevel;
            FadeInTime = value.FadeInTime;
            LowestVolume = value.LowestVolume;
            MaximumAmp = value.MaximumAmp;
        }

        public float GetMixLevel() => MixLevel;
    }
}