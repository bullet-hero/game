using BH.Core.Models.Interfaces;
using BH.SDK.Models.AudioEffects;

namespace BH.Core.Models.Values.Audio
{
    public struct AudioHighpassState : IAudioState
    {
        public float MixLevel;
        public float CutoffFreq;
        
        public AudioHighpassState(AudioHighpass value)
        {
            MixLevel = value.MixLevel;
            CutoffFreq = value.CutoffFreq;
        }

        public float GetMixLevel() => MixLevel;
    }
}