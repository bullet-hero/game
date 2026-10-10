using BH.Core.Models.Interfaces;
using BH.SDK.Models.AudioEffects;

namespace BH.Core.Models.States
{
    public struct AudioCompressorState : IAudioState
    {
        public float MixLevel;
        public float Threshold;
        public float Attack;
        public float Release;
        public float MakeUpGain;
        
        // A null model is an effect not in the chain: AudioRules.MixLevel_Default IS MixLevel_Disabled,
        // so the default instance is the off state, field for field.
        public AudioCompressorState(AudioCompressor value)
        {
            value ??= new AudioCompressor();

            MixLevel = value.MixLevel;
            Threshold = value.Threshold;
            Attack = value.Attack;
            Release = value.Release;
            MakeUpGain = value.MakeUpGain;
        }

        public float GetMixLevel() => MixLevel;
    }
}