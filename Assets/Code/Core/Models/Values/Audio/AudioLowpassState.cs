using BH.SDK.Models.AudioEffects;
using Core.Models.Interfaces;

namespace Core.Models.Values.Audio
{
    public struct AudioLowpassState : IAudioState
    {
        public float MixLevel;
        public float CutoffFreq;
        
        public AudioLowpassState(AudioLowpass value)
        {
            MixLevel = value.MixLevel;
            CutoffFreq = value.CutoffFreq;
        }

        public float GetMixLevel() => MixLevel;
    }
}