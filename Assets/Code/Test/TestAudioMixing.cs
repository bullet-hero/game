using UnityEngine;
using UnityEngine.Audio;

namespace Test
{
    public class TestAudioMixing : MonoBehaviour
    {
        public AudioMixer Mixer;
        
        [Header("Core")]
        [Range(0.01f, 10f)] public float Pitch = 1f;
        [Range(-80f, 20f)] public float Volume = 0f;
        
        [Header("Lowpass")]
        [Range(-80f, 0f)] public float Lowpass_MixLevel = -80f;
        [Range(10f, 22000f)] public float Lowpass_CutoffFreq = 5000f;
        
        [Header("Highpass")]
        [Range(-80f, 0f)] public float Highpass_MixLevel = -80f;
        [Range(10f, 22000f)] public float Highpass_CutoffFreq = 1000f;
        
        [Header("Echo")]
        [Range(-80f, 0f)] public float Echo_MixLevel = -80f;
        [Range(1f, 5000f)] public float Echo_Delay = 100f;
        [Range(0f, 1f)] public float Echo_Decay = 0.8f;
        [Range(0f, 16f)] public float Echo_MaxChannels = 0f;
        [Range(0f, 1f)] public float Echo_DryMix = 1f;
        [Range(0f, 1f)] public float Echo_WetMix = 1f;
        
        [Header("SFX Reverb")]
        [Range(-80f, 0f)] public float SFXReverb_MixLevel = -80f;
        [Range(-10000f, 0f)] public float SFXReverb_DryLevel = 0f;
        [Range(-10000f, 0f)] public float SFXReverb_Room = -10000f;
        [Range(-10000f, 0f)] public float SFXReverb_RoomHF = 0f;
        [Range(-10000f, 0f)] public float SFXReverb_RoomLF = 0f;
        [Range(0.1f, 20f)] public float SFXReverb_DecayTime = 1f;
        [Range(0.1f, 2f)] public float SFXReverb_DecayHFRatio = 0.5f;
        [Range(-10000f, 1000f)] public float SFXReverb_Reflections = -10000f;
        [Range(0f, 0.3f)] public float SFXReverb_ReflectDelay = 0.02f;
        [Range(-10000f, 2000f)] public float SFXReverb_Reverb = 0f;
        [Range(0f, 0.1f)] public float SFXReverb_ReverbDelay = 0.04f;
        [Range(0f, 1f)] public float SFXReverb_Diffusion = 1f;
        [Range(0f, 1f)] public float SFXReverb_Density = 1f;
        [Range(20f, 20000f)] public float SFXReverb_HFReference = 5000f;
        [Range(20f, 1000f)] public float SFXReverb_LFReference = 250f;
        
        [Header("Chorus")]
        [Range(-80f, 0f)] public float Chorus_MixLevel = -80f;
        [Range(0f, 1f)] public float Chorus_DryMix = 0.5f;
        [Range(0f, 1f)] public float Chorus_WetMixTap1 = 0.5f;
        [Range(0f, 1f)] public float Chorus_WetMixTap2 = 0.5f;
        [Range(0f, 1f)] public float Chorus_WetMixTap3 = 0.5f;
        [Range(0f, 100f)] public float Chorus_Delay = 40f;
        [Range(0f, 20f)] public float Chorus_Rate = 0.8f;
        [Range(0f, 1f)] public float Chorus_Depth = 0.03f;
        [Range(-1f, 1f)] public float Chorus_Feedback = 0f;
        
        [Header("Pitch Shifter")]
        [Range(-80f, 0f)] public float PitchShifter_MixLevel = -80f;
        [Range(0.5f, 2f)] public float PitchShifter_Pitch = 1f;
        [Range(256f, 4096f)] public float PitchShifter_FFTSize = 1024f;
        [Range(1f, 32f)] public float PitchShifter_Overlap = 4f;
        [Range(0f, 16f)] public float PitchShifter_MaxChannels = 0f;
        
        [Header("Distortion")]
        [Range(-80f, 0f)] public float Distortion_MixLevel = -80f;
        [Range(0f, 1f)] public float Distortion_Level = 0.5f;
        
        [Header("Flange")]
        [Range(-80f, 0f)] public float Flange_MixLevel = -80f;
        [Range(0f, 1f)] public float Flange_DryMix = 0.45f;
        [Range(0f, 1f)] public float Flange_WetMix = 0.55f;
        [Range(0f, 1f)] public float Flange_Depth = 1f;
        [Range(0f, 20f)] public float Flange_Rate = 0.1f;
        
        [Header("Compressor")]
        [Range(-80f, 0f)] public float Compressor_MixLevel = -80f;
        [Range(-60f, 0f)] public float Compressor_Threshold = 0f;
        [Range(10f, 200f)] public float Compressor_Attack = 50f;
        [Range(120f, 1000f)] public float Compressor_Release = 50f;
        [Range(0f, 30f)] public float Compressor_MakeUpGain = 0f;
        
        [Header("Normalize")]
        [Range(-80f, 0f)] public float Normalize_MixLevel = -80f;
        [Range(0f, 20000f)] public float Normalize_FadeInTime = 5000f;
        [Range(0f, 1f)] public float Normalize_LowestVolume = 0.1f;
        [Range(0f, 100000f)] public float Normalize_MaximumAmp = 20f;
        
        [Header("ParamEQ")]
        [Range(-80f, 0f)] public float ParamEQ_MixLevel = -80f;
        [Range(20f, 22000f)] public float ParamEQ_CenterFreq = 5000f;
        [Range(0.2f, 5f)] public float ParamEQ_OctaveRange = 1f;
        [Range(0.05f, 3f)] public float ParamEQ_FrequencyGain = 2f;

        private void OnEnable()
        {
            ClearFloats();
        }
        private void OnDisable()
        {
            ClearFloats();
        }
        private void Update()
        {
            SetFloats();
        }

        private void SetFloats()
        {
            Mixer.SetFloat(nameof(Pitch), Pitch);
            Mixer.SetFloat(nameof(Volume), Volume);
            
            Mixer.SetFloat(nameof(Lowpass_MixLevel), Lowpass_MixLevel);
            Mixer.SetFloat(nameof(Lowpass_CutoffFreq), Lowpass_CutoffFreq);
            
            Mixer.SetFloat(nameof(Highpass_MixLevel), Highpass_MixLevel);
            Mixer.SetFloat(nameof(Highpass_CutoffFreq), Highpass_CutoffFreq);
            
            Mixer.SetFloat(nameof(Echo_MixLevel), Echo_MixLevel);
            Mixer.SetFloat(nameof(Echo_Delay), Echo_Delay);
            Mixer.SetFloat(nameof(Echo_Decay), Echo_Decay);
            Mixer.SetFloat(nameof(Echo_MaxChannels), Echo_MaxChannels);
            Mixer.SetFloat(nameof(Echo_DryMix), Echo_DryMix);
            Mixer.SetFloat(nameof(Echo_WetMix), Echo_WetMix);
            
            Mixer.SetFloat(nameof(SFXReverb_MixLevel), SFXReverb_MixLevel);
            Mixer.SetFloat(nameof(SFXReverb_DryLevel), SFXReverb_DryLevel);
            Mixer.SetFloat(nameof(SFXReverb_Room), SFXReverb_Room);
            Mixer.SetFloat(nameof(SFXReverb_RoomHF), SFXReverb_RoomHF);
            Mixer.SetFloat(nameof(SFXReverb_RoomLF), SFXReverb_RoomLF);
            Mixer.SetFloat(nameof(SFXReverb_DecayTime), SFXReverb_DecayTime);
            Mixer.SetFloat(nameof(SFXReverb_DecayHFRatio), SFXReverb_DecayHFRatio);
            Mixer.SetFloat(nameof(SFXReverb_Reflections), SFXReverb_Reflections);
            Mixer.SetFloat(nameof(SFXReverb_ReflectDelay), SFXReverb_ReflectDelay);
            Mixer.SetFloat(nameof(SFXReverb_Reverb), SFXReverb_Reverb);
            Mixer.SetFloat(nameof(SFXReverb_ReverbDelay), SFXReverb_ReverbDelay);
            Mixer.SetFloat(nameof(SFXReverb_Diffusion), SFXReverb_Diffusion);
            Mixer.SetFloat(nameof(SFXReverb_Density), SFXReverb_Density);
            Mixer.SetFloat(nameof(SFXReverb_HFReference), SFXReverb_HFReference);
            Mixer.SetFloat(nameof(SFXReverb_LFReference), SFXReverb_LFReference);
            
            Mixer.SetFloat(nameof(Chorus_MixLevel), Chorus_MixLevel);
            Mixer.SetFloat(nameof(Chorus_DryMix), Chorus_DryMix);
            Mixer.SetFloat(nameof(Chorus_WetMixTap1), Chorus_WetMixTap1);
            Mixer.SetFloat(nameof(Chorus_WetMixTap2), Chorus_WetMixTap2);
            Mixer.SetFloat(nameof(Chorus_WetMixTap3), Chorus_WetMixTap3);
            Mixer.SetFloat(nameof(Chorus_Delay), Chorus_Delay);
            Mixer.SetFloat(nameof(Chorus_Rate), Chorus_Rate);
            Mixer.SetFloat(nameof(Chorus_Depth), Chorus_Depth);
            Mixer.SetFloat(nameof(Chorus_Feedback), Chorus_Feedback);
            
            Mixer.SetFloat(nameof(PitchShifter_MixLevel), PitchShifter_MixLevel);
            Mixer.SetFloat(nameof(PitchShifter_Pitch), PitchShifter_Pitch);
            Mixer.SetFloat(nameof(PitchShifter_FFTSize), PitchShifter_FFTSize);
            Mixer.SetFloat(nameof(PitchShifter_Overlap), PitchShifter_Overlap);
            Mixer.SetFloat(nameof(PitchShifter_MaxChannels), PitchShifter_MaxChannels);
            
            Mixer.SetFloat(nameof(Distortion_MixLevel), Distortion_MixLevel);
            Mixer.SetFloat(nameof(Distortion_Level), Distortion_Level);
            
            Mixer.SetFloat(nameof(Flange_MixLevel), Flange_MixLevel);
            Mixer.SetFloat(nameof(Flange_DryMix), Flange_DryMix);
            Mixer.SetFloat(nameof(Flange_WetMix), Flange_WetMix);
            Mixer.SetFloat(nameof(Flange_Depth), Flange_Depth);
            Mixer.SetFloat(nameof(Flange_Rate), Flange_Rate);
            
            Mixer.SetFloat(nameof(Compressor_MixLevel), Compressor_MixLevel);
            Mixer.SetFloat(nameof(Compressor_Threshold), Compressor_Threshold);
            Mixer.SetFloat(nameof(Compressor_Attack), Compressor_Attack);
            Mixer.SetFloat(nameof(Compressor_Release), Compressor_Release);
            Mixer.SetFloat(nameof(Compressor_MakeUpGain), Compressor_MakeUpGain);
            
            Mixer.SetFloat(nameof(Normalize_MixLevel), Normalize_MixLevel);
            Mixer.SetFloat(nameof(Normalize_FadeInTime), Normalize_FadeInTime);
            Mixer.SetFloat(nameof(Normalize_LowestVolume), Normalize_LowestVolume);
            Mixer.SetFloat(nameof(Normalize_MaximumAmp), Normalize_MaximumAmp);
            
            Mixer.SetFloat(nameof(ParamEQ_MixLevel), ParamEQ_MixLevel);
            Mixer.SetFloat(nameof(ParamEQ_CenterFreq), ParamEQ_CenterFreq);
            Mixer.SetFloat(nameof(ParamEQ_OctaveRange), ParamEQ_OctaveRange);
            Mixer.SetFloat(nameof(ParamEQ_FrequencyGain), ParamEQ_FrequencyGain);
        }
        private void ClearFloats()
        {
            Mixer.ClearFloat(nameof(Pitch));
            Mixer.ClearFloat(nameof(Volume));
            
            Mixer.ClearFloat(nameof(Lowpass_MixLevel));
            Mixer.ClearFloat(nameof(Lowpass_CutoffFreq));
            
            Mixer.ClearFloat(nameof(Highpass_MixLevel));
            Mixer.ClearFloat(nameof(Highpass_CutoffFreq));
            
            Mixer.ClearFloat(nameof(Echo_MixLevel));
            Mixer.ClearFloat(nameof(Echo_Delay));
            Mixer.ClearFloat(nameof(Echo_Decay));
            Mixer.ClearFloat(nameof(Echo_MaxChannels));
            Mixer.ClearFloat(nameof(Echo_DryMix));
            Mixer.ClearFloat(nameof(Echo_WetMix));
            
            Mixer.ClearFloat(nameof(SFXReverb_MixLevel));
            Mixer.ClearFloat(nameof(SFXReverb_DryLevel));
            Mixer.ClearFloat(nameof(SFXReverb_Room));
            Mixer.ClearFloat(nameof(SFXReverb_RoomHF));
            Mixer.ClearFloat(nameof(SFXReverb_RoomLF));
            Mixer.ClearFloat(nameof(SFXReverb_DecayTime));
            Mixer.ClearFloat(nameof(SFXReverb_DecayHFRatio));
            Mixer.ClearFloat(nameof(SFXReverb_Reflections));
            Mixer.ClearFloat(nameof(SFXReverb_ReflectDelay));
            Mixer.ClearFloat(nameof(SFXReverb_Reverb));
            Mixer.ClearFloat(nameof(SFXReverb_ReverbDelay));
            Mixer.ClearFloat(nameof(SFXReverb_Diffusion));
            Mixer.ClearFloat(nameof(SFXReverb_Density));
            Mixer.ClearFloat(nameof(SFXReverb_HFReference));
            Mixer.ClearFloat(nameof(SFXReverb_LFReference));
            
            Mixer.ClearFloat(nameof(Chorus_MixLevel));
            Mixer.ClearFloat(nameof(Chorus_DryMix));
            Mixer.ClearFloat(nameof(Chorus_WetMixTap1));
            Mixer.ClearFloat(nameof(Chorus_WetMixTap2));
            Mixer.ClearFloat(nameof(Chorus_WetMixTap3));
            Mixer.ClearFloat(nameof(Chorus_Delay));
            Mixer.ClearFloat(nameof(Chorus_Rate));
            Mixer.ClearFloat(nameof(Chorus_Depth));
            Mixer.ClearFloat(nameof(Chorus_Feedback));
            
            Mixer.ClearFloat(nameof(PitchShifter_MixLevel));
            Mixer.ClearFloat(nameof(PitchShifter_Pitch));
            Mixer.ClearFloat(nameof(PitchShifter_FFTSize));
            Mixer.ClearFloat(nameof(PitchShifter_Overlap));
            Mixer.ClearFloat(nameof(PitchShifter_MaxChannels));
            
            Mixer.ClearFloat(nameof(Distortion_MixLevel));
            Mixer.ClearFloat(nameof(Distortion_Level));
            
            Mixer.ClearFloat(nameof(Flange_MixLevel));
            Mixer.ClearFloat(nameof(Flange_DryMix));
            Mixer.ClearFloat(nameof(Flange_WetMix));
            Mixer.ClearFloat(nameof(Flange_Depth));
            Mixer.ClearFloat(nameof(Flange_Rate));
            
            Mixer.ClearFloat(nameof(Compressor_MixLevel));
            Mixer.ClearFloat(nameof(Compressor_Threshold));
            Mixer.ClearFloat(nameof(Compressor_Attack));
            Mixer.ClearFloat(nameof(Compressor_Release));
            Mixer.ClearFloat(nameof(Compressor_MakeUpGain));
            
            Mixer.ClearFloat(nameof(Normalize_MixLevel));
            Mixer.ClearFloat(nameof(Normalize_FadeInTime));
            Mixer.ClearFloat(nameof(Normalize_LowestVolume));
            Mixer.ClearFloat(nameof(Normalize_MaximumAmp));
            
            Mixer.ClearFloat(nameof(ParamEQ_MixLevel));
            Mixer.ClearFloat(nameof(ParamEQ_CenterFreq));
            Mixer.ClearFloat(nameof(ParamEQ_OctaveRange));
            Mixer.ClearFloat(nameof(ParamEQ_FrequencyGain));
        }
    }
}