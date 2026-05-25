using BH.Core.Models.Interfaces;
using BH.SDK.Models.AudioEffects;

namespace BH.Core.Models.Values.Audio
{
    public struct AudioDistortionState : IAudioState
    {
        public float MixLevel;
        public float Level;
        
        public AudioDistortionState(AudioDistortion value)
        {
            MixLevel = value.MixLevel;
            Level = value.Level;
        }

        public float GetMixLevel() => MixLevel;
    }
}