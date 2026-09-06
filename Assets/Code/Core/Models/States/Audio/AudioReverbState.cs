using BH.Core.Models.Interfaces;
using BH.SDK.Models.AudioEffects;

namespace BH.Core.Models.States
{
    public struct AudioReverbState : IAudioState
    {
        public float MixLevel;
        public float DryLevel;
        public float Room;
        public float RoomHF;
        public float RoomLF;
        public float DecayTime;
        public float DecayHFRatio;
        public float Reflections;
        public float ReflectDelay;
        public float Reverb;
        public float ReverbDelay;
        public float Diffusion;
        public float Density;
        public float HFReference;
        public float LFReference;
        
        // A NULL MODEL IS AN EFFECT THAT IS NOT IN THE CHAIN, and the state it produces is
        // exactly the one an untouched AudioReverb produced before it started being born null:
        // AudioRules.MixLevel_Default IS MixLevel_Disabled, so the default instance is the
        // off state, field for field.
        public AudioReverbState(AudioReverb value)
        {
            value ??= new AudioReverb();

            MixLevel = value.MixLevel;
            DryLevel = value.DryLevel;
            Room = value.Room;
            RoomHF = value.RoomHF;
            RoomLF = value.RoomLF;
            DecayTime = value.DecayTime;
            DecayHFRatio = value.DecayHFRatio;
            Reflections = value.Reflections;
            ReflectDelay = value.ReflectDelay;
            Reverb = value.Reverb;
            ReverbDelay = value.ReverbDelay;
            Diffusion = value.Diffusion;
            Density = value.Density;
            HFReference = value.HFReference;
            LFReference = value.LFReference;
        }

        public float GetMixLevel() => MixLevel;
    }
}