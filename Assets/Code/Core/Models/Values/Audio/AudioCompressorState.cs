using BH.Core.Models.Interfaces;
using BH.SDK.Models.AudioEffects;

namespace BH.Core.Models.Values.Audio
{
    public struct AudioCompressorState : IAudioState
    {
        public float MixLevel;
        public float Threshold;
        public float Attack;
        public float Release;
        public float MakeUpGain;
        
        public AudioCompressorState(AudioCompressor value)
        {
            MixLevel = value.MixLevel;
            Threshold = value.Threshold;
            Attack = value.Attack;
            Release = value.Release;
            MakeUpGain = value.MakeUpGain;
        }

        public float GetMixLevel() => MixLevel;
    }
}