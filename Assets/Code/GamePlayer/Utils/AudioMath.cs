using BH.Core.Extensions;
using BH.Core.Models.Instances;
using BH.Core.Models.States;
using BH.Core.Utils;
using BH.GamePlayer.Models.Audio;
using BH.SDK.Rules;
using BH.Shared;
using BH.Shared.Collections;
using BH.Shared.Primitives;
using BH.Shared.Utils;
using UnityEngine.Audio;

namespace BH.GamePlayer.Utils
{
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public static class AudioMath
    {
        public static void SetMixer(this AudioMixer mixer, ref AudioProperties properties, int propertyIndex)
        {
            var property = AudioGameStatic.Properties[propertyIndex];
            var value = AudioProperties.GetData<float>(ref properties, propertyIndex);
            mixer.SetFloat(property.Name, value);
        }
        public static void ResetMixer(this AudioMixer mixer, int propertyIndex)
        {
            var property = AudioGameStatic.Properties[propertyIndex];
            mixer.ClearFloat(property.Name);
        }
        
        public static void GetAudioLowpass(ref AudioLowpassState value,
            ref AudioProperties properties, ref FixedBitArray64 mask)
        {
            var activeMixLevel = value.IsActive();
            var activeCutoffFreq = HasDiff(value.CutoffFreq, AudioRules.Lowpass.CutoffFreq_Default);
            
            mask.Set(AudioGameStatic.Index_Lowpass_MixLevel, activeMixLevel);
            mask.Set(AudioGameStatic.Index_Lowpass_CutoffFreq, activeCutoffFreq);
            
            properties.Lowpass_MixLevel = activeMixLevel ? value.MixLevel : AudioRules.MixLevel_Default;
            properties.Lowpass_CutoffFreq = activeCutoffFreq ? value.CutoffFreq : AudioRules.Lowpass.CutoffFreq_Default;
        }
        public static void GetAudioHighpass(ref AudioHighpassState value,
            ref AudioProperties properties, ref FixedBitArray64 mask)
        {
            var activeMixLevel = value.IsActive();
            var activeCutoffFreq = HasDiff(value.CutoffFreq, AudioRules.Highpass.CutoffFreq_Default);
            
            mask.Set(AudioGameStatic.Index_Highpass_MixLevel, activeMixLevel);
            mask.Set(AudioGameStatic.Index_Highpass_CutoffFreq, activeCutoffFreq);
            
            properties.Highpass_MixLevel = activeMixLevel ? value.MixLevel : AudioRules.MixLevel_Default;
            properties.Highpass_CutoffFreq = activeCutoffFreq ? value.CutoffFreq : AudioRules.Highpass.CutoffFreq_Default;
        }
        public static void GetAudioEcho(ref AudioEchoState value,
            ref AudioProperties properties, ref FixedBitArray64 mask)
        {
            var activeMixLevel = value.IsActive();
            var activeDelay = HasDiff(value.Delay, AudioRules.Echo.Delay_Default);
            var activeDecay = HasDiff(value.Decay, AudioRules.Echo.Decay_Default);
            var activeMaxChannels = HasDiff(value.MaxChannels, AudioRules.Echo.MaxChannels_Default);
            var activeDryMix = HasDiff(value.DryMix, AudioRules.Echo.DryMix_Default);
            var activeWetMix = HasDiff(value.WetMix, AudioRules.Echo.WetMix_Default);
            
            mask.Set(AudioGameStatic.Index_Echo_MixLevel, activeMixLevel);
            mask.Set(AudioGameStatic.Index_Echo_Delay, activeDelay);
            mask.Set(AudioGameStatic.Index_Echo_Decay, activeDecay);
            mask.Set(AudioGameStatic.Index_Echo_MaxChannels, activeMaxChannels);
            mask.Set(AudioGameStatic.Index_Echo_DryMix, activeDryMix);
            mask.Set(AudioGameStatic.Index_Echo_WetMix, activeWetMix);
            
            properties.Echo_MixLevel = activeMixLevel ? value.MixLevel : AudioRules.MixLevel_Default;
            properties.Echo_Delay = activeDelay ? value.Delay : AudioRules.Echo.Delay_Default;
            properties.Echo_Decay = activeDecay ? value.Decay : AudioRules.Echo.Decay_Default;
            properties.Echo_MaxChannels = activeMaxChannels ? value.MaxChannels : AudioRules.Echo.MaxChannels_Default;
            properties.Echo_DryMix = activeDryMix ? value.DryMix : AudioRules.Echo.DryMix_Default;
            properties.Echo_WetMix = activeWetMix ? value.WetMix : AudioRules.Echo.WetMix_Default;
        }
        public static void GetAudioReverb(ref AudioReverbState value,
            ref AudioProperties properties, ref FixedBitArray64 mask)
        {
            var activeMixLevel = value.IsActive();
            var activeDryLevel = HasDiff(value.DryLevel, AudioRules.Reverb.DryLevel_Default);
            var activeRoom = HasDiff(value.Room, AudioRules.Reverb.Room_Default);
            var activeRoomHF = HasDiff(value.RoomHF, AudioRules.Reverb.RoomHF_Default);
            var activeRoomLF = HasDiff(value.RoomLF, AudioRules.Reverb.RoomLF_Default);
            var activeDecayTime = HasDiff(value.DecayTime, AudioRules.Reverb.DecayTime_Default);
            var activeDecayHFRatio = HasDiff(value.DecayHFRatio, AudioRules.Reverb.DecayHFRatio_Default);
            var activeReflections = HasDiff(value.Reflections, AudioRules.Reverb.Reflections_Default);
            var activeReflectDelay = HasDiff(value.ReflectDelay, AudioRules.Reverb.ReflectDelay_Default);
            var activeReverb = HasDiff(value.Reverb, AudioRules.Reverb.Reverb_Default);
            var activeReverbDelay = HasDiff(value.ReverbDelay, AudioRules.Reverb.ReverbDelay_Default);
            var activeDiffusion = HasDiff(value.Diffusion, AudioRules.Reverb.Diffusion_Default);
            var activeDensity = HasDiff(value.Density, AudioRules.Reverb.Density_Default);
            var activeHFReference = HasDiff(value.HFReference, AudioRules.Reverb.HFReference_Default);
            var activeLFReference = HasDiff(value.LFReference, AudioRules.Reverb.LFReference_Default);
            
            mask.Set(AudioGameStatic.Index_SFXReverb_MixLevel, activeMixLevel);
            mask.Set(AudioGameStatic.Index_SFXReverb_DryLevel, activeDryLevel);
            mask.Set(AudioGameStatic.Index_SFXReverb_Room, activeRoom);
            mask.Set(AudioGameStatic.Index_SFXReverb_RoomHF, activeRoomHF);
            mask.Set(AudioGameStatic.Index_SFXReverb_RoomLF, activeRoomLF);
            mask.Set(AudioGameStatic.Index_SFXReverb_DecayTime, activeDecayTime);
            mask.Set(AudioGameStatic.Index_SFXReverb_DecayHFRatio, activeDecayHFRatio);
            mask.Set(AudioGameStatic.Index_SFXReverb_Reflections, activeReflections);
            mask.Set(AudioGameStatic.Index_SFXReverb_ReflectDelay, activeReflectDelay);
            mask.Set(AudioGameStatic.Index_SFXReverb_Reverb, activeReverb);
            mask.Set(AudioGameStatic.Index_SFXReverb_ReverbDelay, activeReverbDelay);
            mask.Set(AudioGameStatic.Index_SFXReverb_Diffusion, activeDiffusion);
            mask.Set(AudioGameStatic.Index_SFXReverb_Density, activeDensity);
            mask.Set(AudioGameStatic.Index_SFXReverb_HFReference, activeHFReference);
            mask.Set(AudioGameStatic.Index_SFXReverb_LFReference, activeLFReference);
            
            properties.Reverb_MixLevel = activeMixLevel ? value.MixLevel : AudioRules.MixLevel_Default;
            properties.Reverb_DryLevel = activeDryLevel ? value.DryLevel : AudioRules.Reverb.DryLevel_Default;
            properties.Reverb_Room = activeRoom ? value.Room : AudioRules.Reverb.Room_Default;
            properties.Reverb_RoomHF = activeRoomHF ? value.RoomHF : AudioRules.Reverb.RoomHF_Default;
            properties.Reverb_RoomLF = activeRoomLF ? value.RoomLF : AudioRules.Reverb.RoomLF_Default;
            properties.Reverb_DecayTime = activeDecayTime ? value.DecayTime : AudioRules.Reverb.DecayTime_Default;
            properties.Reverb_DecayHFRatio = activeDecayHFRatio ? value.DecayHFRatio : AudioRules.Reverb.DecayHFRatio_Default;
            properties.Reverb_Reflections = activeReflections ? value.Reflections : AudioRules.Reverb.Reflections_Default;
            properties.Reverb_ReflectDelay = activeReflectDelay ? value.ReflectDelay : AudioRules.Reverb.ReflectDelay_Default;
            properties.Reverb_Reverb = activeReverb ? value.Reverb : AudioRules.Reverb.Reverb_Default;
            properties.Reverb_ReverbDelay = activeReverbDelay ? value.ReverbDelay : AudioRules.Reverb.ReverbDelay_Default;
            properties.Reverb_Diffusion = activeDiffusion ? value.Diffusion : AudioRules.Reverb.Diffusion_Default;
            properties.Reverb_Density = activeDensity ? value.Density : AudioRules.Reverb.Density_Default;
            properties.Reverb_HFReference = activeHFReference ? value.HFReference : AudioRules.Reverb.HFReference_Default;
            properties.Reverb_LFReference = activeLFReference ? value.LFReference : AudioRules.Reverb.LFReference_Default;
        }
        public static void GetAudioChorus(ref AudioChorusState value,
            ref AudioProperties properties, ref FixedBitArray64 mask)
        {
            var activeMixLevel = value.IsActive();
            var activeDryMix = HasDiff(value.DryMix, AudioRules.Chorus.DryMix_Default);
            var activeWetMixTap1 = HasDiff(value.WetMixTap1, AudioRules.Chorus.WetMixTap1_Default);
            var activeWetMixTap2 = HasDiff(value.WetMixTap2, AudioRules.Chorus.WetMixTap2_Default);
            var activeWetMixTap3 = HasDiff(value.WetMixTap3, AudioRules.Chorus.WetMixTap3_Default);
            var activeDelay = HasDiff(value.Delay, AudioRules.Chorus.Delay_Default);
            var activeRate = HasDiff(value.Rate, AudioRules.Chorus.Rate_Default);
            var activeDepth = HasDiff(value.Depth, AudioRules.Chorus.Depth_Default);
            var activeFeedback = HasDiff(value.Feedback, AudioRules.Chorus.Feedback_Default);
            
            mask.Set(AudioGameStatic.Index_Chorus_MixLevel, activeMixLevel);
            mask.Set(AudioGameStatic.Index_Chorus_DryMix, activeDryMix);
            mask.Set(AudioGameStatic.Index_Chorus_WetMixTap1, activeWetMixTap1);
            mask.Set(AudioGameStatic.Index_Chorus_WetMixTap2, activeWetMixTap2);
            mask.Set(AudioGameStatic.Index_Chorus_WetMixTap3, activeWetMixTap3);
            mask.Set(AudioGameStatic.Index_Chorus_Delay, activeDelay);
            mask.Set(AudioGameStatic.Index_Chorus_Rate, activeRate);
            mask.Set(AudioGameStatic.Index_Chorus_Depth, activeDepth);
            mask.Set(AudioGameStatic.Index_Chorus_Feedback, activeFeedback);
            
            properties.Chorus_MixLevel = activeMixLevel ? value.MixLevel : AudioRules.MixLevel_Default;
            properties.Chorus_DryMix = activeDryMix ? value.DryMix : AudioRules.Chorus.DryMix_Default;
            properties.Chorus_WetMixTap1 = activeWetMixTap1 ? value.WetMixTap1 : AudioRules.Chorus.WetMixTap1_Default;
            properties.Chorus_WetMixTap2 = activeWetMixTap2 ? value.WetMixTap2 : AudioRules.Chorus.WetMixTap2_Default;
            properties.Chorus_WetMixTap3 = activeWetMixTap3 ? value.WetMixTap3 : AudioRules.Chorus.WetMixTap3_Default;
            properties.Chorus_Delay = activeDelay ? value.Delay : AudioRules.Chorus.Delay_Default;
            properties.Chorus_Rate = activeRate ? value.Rate : AudioRules.Chorus.Rate_Default;
            properties.Chorus_Depth = activeDepth ? value.Depth : AudioRules.Chorus.Depth_Default;
            properties.Chorus_Feedback = activeFeedback ? value.Feedback : AudioRules.Chorus.Feedback_Default;
        }
        public static void GetAudioPitchShifter(ref AudioPitchShifterState value,
            ref AudioProperties properties, ref FixedBitArray64 mask)
        {
            var activeMixLevel = value.IsActive();
            var activePitch = HasDiff(value.Pitch, AudioRules.PitchShifter.Pitch_Default);
            var activeFFTSize = HasDiff(value.FFTSize, AudioRules.PitchShifter.FFTSize_Default);
            var activeOverlap = HasDiff(value.Overlap, AudioRules.PitchShifter.Overlap_Default);
            var activeMaxChannels = HasDiff(value.MaxChannels, AudioRules.PitchShifter.MaxChannels_Default);
            
            mask.Set(AudioGameStatic.Index_PitchShifter_MixLevel, activeMixLevel);
            mask.Set(AudioGameStatic.Index_PitchShifter_Pitch, activePitch);
            mask.Set(AudioGameStatic.Index_PitchShifter_FFTSize, activeFFTSize);
            mask.Set(AudioGameStatic.Index_PitchShifter_Overlap, activeOverlap);
            mask.Set(AudioGameStatic.Index_PitchShifter_MaxChannels, activeMaxChannels);
            
            properties.PitchShifter_MixLevel = activeMixLevel ? value.MixLevel : AudioRules.MixLevel_Default;
            properties.PitchShifter_Pitch = activePitch ? value.Pitch : AudioRules.PitchShifter.Pitch_Default;
            properties.PitchShifter_FFTSize = activeFFTSize ? value.FFTSize : AudioRules.PitchShifter.FFTSize_Default;
            properties.PitchShifter_Overlap = activeOverlap ? value.Overlap : AudioRules.PitchShifter.Overlap_Default;
            properties.PitchShifter_MaxChannels = activeMaxChannels ? value.MaxChannels : AudioRules.PitchShifter.MaxChannels_Default;
        }
        public static void GetAudioDistortion(ref AudioDistortionState value,
            ref AudioProperties properties, ref FixedBitArray64 mask)
        {
            var activeMixLevel = value.IsActive();
            var activeLevel = HasDiff(value.Level, AudioRules.Distortion.Level_Default);
            
            mask.Set(AudioGameStatic.Index_Distortion_MixLevel, activeMixLevel);
            mask.Set(AudioGameStatic.Index_Distortion_Level, activeLevel);
            
            properties.Distortion_MixLevel = activeMixLevel ? value.MixLevel : AudioRules.MixLevel_Default;
            properties.Distortion_Level = activeLevel ? value.Level : AudioRules.Distortion.Level_Default;
        }
        public static void GetAudioFlange(ref AudioFlangeState value,
            ref AudioProperties properties, ref FixedBitArray64 mask)
        {
            var activeMixLevel = value.IsActive();
            var activeDryMix = HasDiff(value.DryMix, AudioRules.Flange.DryMix_Default);
            var activeWetMix = HasDiff(value.WetMix, AudioRules.Flange.WetMix_Default);
            var activeDepth = HasDiff(value.Depth, AudioRules.Flange.Depth_Default);
            var activeRate = HasDiff(value.Rate, AudioRules.Flange.Rate_Default);
            
            mask.Set(AudioGameStatic.Index_Flange_MixLevel, activeMixLevel);
            mask.Set(AudioGameStatic.Index_Flange_DryMix, activeDryMix);
            mask.Set(AudioGameStatic.Index_Flange_WetMix, activeWetMix);
            mask.Set(AudioGameStatic.Index_Flange_Depth, activeDepth);
            mask.Set(AudioGameStatic.Index_Flange_Rate, activeRate);
            
            properties.Flange_MixLevel = activeMixLevel ? value.MixLevel : AudioRules.MixLevel_Default;
            properties.Flange_DryMix = activeDryMix ? value.DryMix : AudioRules.Flange.DryMix_Default;
            properties.Flange_WetMix = activeWetMix ? value.WetMix : AudioRules.Flange.WetMix_Default;
            properties.Flange_Depth = activeDepth ? value.Depth : AudioRules.Flange.Depth_Default;
            properties.Flange_Rate = activeRate ? value.Rate : AudioRules.Flange.Rate_Default;
        }
        public static void GetAudioCompressor(ref AudioCompressorState value,
            ref AudioProperties properties, ref FixedBitArray64 mask)
        {
            var activeMixLevel = value.IsActive();
            var activeThreshold = HasDiff(value.Threshold, AudioRules.Compressor.Threshold_Default);
            var activeAttack = HasDiff(value.Attack, AudioRules.Compressor.Attack_Default);
            var activeRelease = HasDiff(value.Release, AudioRules.Compressor.Release_Default);
            var activeMakeUpGain = HasDiff(value.MakeUpGain, AudioRules.Compressor.MakeUpGain_Default);
            
            mask.Set(AudioGameStatic.Index_Compressor_MixLevel, activeMixLevel);
            mask.Set(AudioGameStatic.Index_Compressor_Threshold, activeThreshold);
            mask.Set(AudioGameStatic.Index_Compressor_Attack, activeAttack);
            mask.Set(AudioGameStatic.Index_Compressor_Release, activeRelease);
            mask.Set(AudioGameStatic.Index_Compressor_MakeUpGain, activeMakeUpGain);
            
            properties.Compressor_MixLevel = activeMixLevel ? value.MixLevel : AudioRules.MixLevel_Default;
            properties.Compressor_Threshold = activeThreshold ? value.Threshold : AudioRules.Compressor.Threshold_Default;
            properties.Compressor_Attack = activeAttack ? value.Attack : AudioRules.Compressor.Attack_Default;
            properties.Compressor_Release = activeRelease ? value.Release : AudioRules.Compressor.Release_Default;
            properties.Compressor_MakeUpGain = activeMakeUpGain ? value.MakeUpGain : AudioRules.Compressor.MakeUpGain_Default;
        }
        public static void GetAudioNormalize(ref AudioNormalizeState value,
            ref AudioProperties properties, ref FixedBitArray64 mask)
        {
            var activeMixLevel = value.IsActive();
            var activeFadeInTime = HasDiff(value.FadeInTime, AudioRules.Normalize.FadeInTime_Default);
            var activeLowestVolume = HasDiff(value.LowestVolume, AudioRules.Normalize.LowestVolume_Default);
            var activeMaximumAmp = HasDiff(value.MaximumAmp, AudioRules.Normalize.MaximumAmp_Default);
            
            mask.Set(AudioGameStatic.Index_Normalize_MixLevel, activeMixLevel);
            mask.Set(AudioGameStatic.Index_Normalize_FadeInTime, activeFadeInTime);
            mask.Set(AudioGameStatic.Index_Normalize_LowestVolume, activeLowestVolume);
            mask.Set(AudioGameStatic.Index_Normalize_MaximumAmp, activeMaximumAmp);
            
            properties.Normalize_MixLevel = activeMixLevel ? value.MixLevel : AudioRules.MixLevel_Default;
            properties.Normalize_FadeInTime = activeFadeInTime ? value.FadeInTime : AudioRules.Normalize.FadeInTime_Default;
            properties.Normalize_LowestVolume = activeLowestVolume ? value.LowestVolume : AudioRules.Normalize.LowestVolume_Default;
            properties.Normalize_MaximumAmp = activeMaximumAmp ? value.MaximumAmp : AudioRules.Normalize.MaximumAmp_Default;
        }
        public static void GetAudioParamEQ(ref AudioParamEQState value,
            ref AudioProperties properties, ref FixedBitArray64 mask)
        {
            var activeMixLevel = value.IsActive();
            var activeCenterFreq = HasDiff(value.CenterFreq, AudioRules.ParamEQ.CenterFreq_Default);
            var activeOctaveRange = HasDiff(value.OctaveRange, AudioRules.ParamEQ.OctaveRange_Default);
            var activeFrequencyGain = HasDiff(value.FrequencyGain, AudioRules.ParamEQ.FrequencyGain_Default);
            
            mask.Set(AudioGameStatic.Index_ParamEQ_MixLevel, activeMixLevel);
            mask.Set(AudioGameStatic.Index_ParamEQ_CenterFreq, activeCenterFreq);
            mask.Set(AudioGameStatic.Index_ParamEQ_OctaveRange, activeOctaveRange);
            mask.Set(AudioGameStatic.Index_ParamEQ_FrequencyGain, activeFrequencyGain);
            
            properties.ParamEQ_MixLevel = activeMixLevel ? value.MixLevel : AudioRules.MixLevel_Default;
            properties.ParamEQ_CenterFreq = activeCenterFreq ? value.CenterFreq : AudioRules.ParamEQ.CenterFreq_Default;
            properties.ParamEQ_OctaveRange = activeOctaveRange ? value.OctaveRange : AudioRules.ParamEQ.OctaveRange_Default;
            properties.ParamEQ_FrequencyGain = activeFrequencyGain ? value.FrequencyGain : AudioRules.ParamEQ.FrequencyGain_Default;
        }

        private static bool HasDiff(float a, float b) => !BHMath.Approximately(a, b);
    }
}