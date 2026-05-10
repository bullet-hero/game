using BH.Player.Models.Audio;
using BH.Player.Models.Effects;
using BH.Shared.Collections;
using BHSDK.Models;
using BHSDK.Rules;
using BHSDK.Utils;
using Core.Extensions;
using Core.Models.Instances;
using Core.Models.Values.Audio;
using Core.Utils;
using UnityEngine.Audio;

namespace BH.Player.Utils
{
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
        public static void GetAudio(ref AudioEffectsInstance instance,
            out AudioProperties properties, out FixedBitArray64 mask)
        {
            properties = new AudioProperties();
            mask = FixedBitArray64.ConstNone;
            
            GetAudioLowpass(ref instance.Lowpass, ref properties, ref mask);
            GetAudioHighpass(ref instance.Highpass, ref properties, ref mask);
            GetAudioEcho(ref instance.Echo, ref properties, ref mask);
            GetAudioReverb(ref instance.Reverb, ref properties, ref mask);
            GetAudioChorus(ref instance.Chorus, ref properties, ref mask);
            GetAudioPitchShifter(ref instance.PitchShifter, ref properties, ref mask);
            GetAudioDistortion(ref instance.Distortion, ref properties, ref mask);
            GetAudioFlange(ref instance.Flange, ref properties, ref mask);
            GetAudioCompressor(ref instance.Compressor, ref properties, ref mask);
            GetAudioNormalize(ref instance.Normalize, ref properties, ref mask);
            GetAudioParamEQ(ref instance.ParamEQ, ref properties, ref mask);
        }
        
        private static void GetAudioLowpass(ref AudioLowpassState state,
            ref AudioProperties properties, ref FixedBitArray64 mask)
        {
            var activeMixLevel = state.IsActive();
            var activeCutoffFreq = HasDiff(state.CutoffFreq, AudioRules.Lowpass.CutoffFreq_Default);
            
            mask.Set(AudioGameStatic.Index_Lowpass_MixLevel, activeMixLevel);
            mask.Set(AudioGameStatic.Index_Lowpass_CutoffFreq, activeCutoffFreq);
            
            properties.Lowpass_MixLevel = activeMixLevel ? state.MixLevel : AudioRules.MixLevel_Default;
            properties.Lowpass_CutoffFreq = activeCutoffFreq ? state.CutoffFreq : AudioRules.Lowpass.CutoffFreq_Default;
        }
        private static void GetAudioHighpass(ref AudioHighpassState state,
            ref AudioProperties properties, ref FixedBitArray64 mask)
        {
            var activeMixLevel = state.IsActive();
            var activeCutoffFreq = HasDiff(state.CutoffFreq, AudioRules.Highpass.CutoffFreq_Default);
            
            mask.Set(AudioGameStatic.Index_Highpass_MixLevel, activeMixLevel);
            mask.Set(AudioGameStatic.Index_Highpass_CutoffFreq, activeCutoffFreq);
            
            properties.Highpass_MixLevel = activeMixLevel ? state.MixLevel : AudioRules.MixLevel_Default;
            properties.Highpass_CutoffFreq = activeCutoffFreq ? state.CutoffFreq : AudioRules.Highpass.CutoffFreq_Default;
        }
        private static void GetAudioEcho(ref AudioEchoState state,
            ref AudioProperties properties, ref FixedBitArray64 mask)
        {
            var activeMixLevel = state.IsActive();
            var activeDelay = HasDiff(state.Delay, AudioRules.Echo.Delay_Default);
            var activeDecay = HasDiff(state.Decay, AudioRules.Echo.Decay_Default);
            var activeMaxChannels = HasDiff(state.MaxChannels, AudioRules.Echo.MaxChannels_Default);
            var activeDryMix = HasDiff(state.DryMix, AudioRules.Echo.DryMix_Default);
            var activeWetMix = HasDiff(state.WetMix, AudioRules.Echo.WetMix_Default);
            
            mask.Set(AudioGameStatic.Index_Echo_MixLevel, activeMixLevel);
            mask.Set(AudioGameStatic.Index_Echo_Delay, activeDelay);
            mask.Set(AudioGameStatic.Index_Echo_Decay, activeDecay);
            mask.Set(AudioGameStatic.Index_Echo_MaxChannels, activeMaxChannels);
            mask.Set(AudioGameStatic.Index_Echo_DryMix, activeDryMix);
            mask.Set(AudioGameStatic.Index_Echo_WetMix, activeWetMix);
            
            properties.Echo_MixLevel = activeMixLevel ? state.MixLevel : AudioRules.MixLevel_Default;
            properties.Echo_Delay = activeDelay ? state.Delay : AudioRules.Echo.Delay_Default;
            properties.Echo_Decay = activeDecay ? state.Decay : AudioRules.Echo.Decay_Default;
            properties.Echo_MaxChannels = activeMaxChannels ? state.MaxChannels : AudioRules.Echo.MaxChannels_Default;
            properties.Echo_DryMix = activeDryMix ? state.DryMix : AudioRules.Echo.DryMix_Default;
            properties.Echo_WetMix = activeWetMix ? state.WetMix : AudioRules.Echo.WetMix_Default;
        }
        private static void GetAudioReverb(ref AudioReverbState state,
            ref AudioProperties properties, ref FixedBitArray64 mask)
        {
            var activeMixLevel = state.IsActive();
            var activeDryLevel = HasDiff(state.DryLevel, AudioRules.Reverb.DryLevel_Default);
            var activeRoom = HasDiff(state.Room, AudioRules.Reverb.Room_Default);
            var activeRoomHF = HasDiff(state.RoomHF, AudioRules.Reverb.RoomHF_Default);
            var activeRoomLF = HasDiff(state.RoomLF, AudioRules.Reverb.RoomLF_Default);
            var activeDecayTime = HasDiff(state.DecayTime, AudioRules.Reverb.DecayTime_Default);
            var activeDecayHFRatio = HasDiff(state.DecayHFRatio, AudioRules.Reverb.DecayHFRatio_Default);
            var activeReflections = HasDiff(state.Reflections, AudioRules.Reverb.Reflections_Default);
            var activeReflectDelay = HasDiff(state.ReflectDelay, AudioRules.Reverb.ReflectDelay_Default);
            var activeReverb = HasDiff(state.Reverb, AudioRules.Reverb.Reverb_Default);
            var activeReverbDelay = HasDiff(state.ReverbDelay, AudioRules.Reverb.ReverbDelay_Default);
            var activeDiffusion = HasDiff(state.Diffusion, AudioRules.Reverb.Diffusion_Default);
            var activeDensity = HasDiff(state.Density, AudioRules.Reverb.Density_Default);
            var activeHFReference = HasDiff(state.HFReference, AudioRules.Reverb.HFReference_Default);
            var activeLFReference = HasDiff(state.LFReference, AudioRules.Reverb.LFReference_Default);
            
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
            
            properties.Reverb_MixLevel = activeMixLevel ? state.MixLevel : AudioRules.MixLevel_Default;
            properties.Reverb_DryLevel = activeDryLevel ? state.DryLevel : AudioRules.Reverb.DryLevel_Default;
            properties.Reverb_Room = activeRoom ? state.Room : AudioRules.Reverb.Room_Default;
            properties.Reverb_RoomHF = activeRoomHF ? state.RoomHF : AudioRules.Reverb.RoomHF_Default;
            properties.Reverb_RoomLF = activeRoomLF ? state.RoomLF : AudioRules.Reverb.RoomLF_Default;
            properties.Reverb_DecayTime = activeDecayTime ? state.DecayTime : AudioRules.Reverb.DecayTime_Default;
            properties.Reverb_DecayHFRatio = activeDecayHFRatio ? state.DecayHFRatio : AudioRules.Reverb.DecayHFRatio_Default;
            properties.Reverb_Reflections = activeReflections ? state.Reflections : AudioRules.Reverb.Reflections_Default;
            properties.Reverb_ReflectDelay = activeReflectDelay ? state.ReflectDelay : AudioRules.Reverb.ReflectDelay_Default;
            properties.Reverb_Reverb = activeReverb ? state.Reverb : AudioRules.Reverb.Reverb_Default;
            properties.Reverb_ReverbDelay = activeReverbDelay ? state.ReverbDelay : AudioRules.Reverb.ReverbDelay_Default;
            properties.Reverb_Diffusion = activeDiffusion ? state.Diffusion : AudioRules.Reverb.Diffusion_Default;
            properties.Reverb_Density = activeDensity ? state.Density : AudioRules.Reverb.Density_Default;
            properties.Reverb_HFReference = activeHFReference ? state.HFReference : AudioRules.Reverb.HFReference_Default;
            properties.Reverb_LFReference = activeLFReference ? state.LFReference : AudioRules.Reverb.LFReference_Default;
        }
        private static void GetAudioChorus(ref AudioChorusState state,
            ref AudioProperties properties, ref FixedBitArray64 mask)
        {
            var activeMixLevel = state.IsActive();
            var activeDryMix = HasDiff(state.DryMix, AudioRules.Chorus.DryMix_Default);
            var activeWetMixTap1 = HasDiff(state.WetMixTap1, AudioRules.Chorus.WetMixTap1_Default);
            var activeWetMixTap2 = HasDiff(state.WetMixTap2, AudioRules.Chorus.WetMixTap2_Default);
            var activeWetMixTap3 = HasDiff(state.WetMixTap3, AudioRules.Chorus.WetMixTap3_Default);
            var activeDelay = HasDiff(state.Delay, AudioRules.Chorus.Delay_Default);
            var activeRate = HasDiff(state.Rate, AudioRules.Chorus.Rate_Default);
            var activeDepth = HasDiff(state.Depth, AudioRules.Chorus.Depth_Default);
            var activeFeedback = HasDiff(state.Feedback, AudioRules.Chorus.Feedback_Default);
            
            mask.Set(AudioGameStatic.Index_Chorus_MixLevel, activeMixLevel);
            mask.Set(AudioGameStatic.Index_Chorus_DryMix, activeDryMix);
            mask.Set(AudioGameStatic.Index_Chorus_WetMixTap1, activeWetMixTap1);
            mask.Set(AudioGameStatic.Index_Chorus_WetMixTap2, activeWetMixTap2);
            mask.Set(AudioGameStatic.Index_Chorus_WetMixTap3, activeWetMixTap3);
            mask.Set(AudioGameStatic.Index_Chorus_Delay, activeDelay);
            mask.Set(AudioGameStatic.Index_Chorus_Rate, activeRate);
            mask.Set(AudioGameStatic.Index_Chorus_Depth, activeDepth);
            mask.Set(AudioGameStatic.Index_Chorus_Feedback, activeFeedback);
            
            properties.Chorus_MixLevel = activeMixLevel ? state.MixLevel : AudioRules.MixLevel_Default;
            properties.Chorus_DryMix = activeDryMix ? state.DryMix : AudioRules.Chorus.DryMix_Default;
            properties.Chorus_WetMixTap1 = activeWetMixTap1 ? state.WetMixTap1 : AudioRules.Chorus.WetMixTap1_Default;
            properties.Chorus_WetMixTap2 = activeWetMixTap2 ? state.WetMixTap2 : AudioRules.Chorus.WetMixTap2_Default;
            properties.Chorus_WetMixTap3 = activeWetMixTap3 ? state.WetMixTap3 : AudioRules.Chorus.WetMixTap3_Default;
            properties.Chorus_Delay = activeDelay ? state.Delay : AudioRules.Chorus.Delay_Default;
            properties.Chorus_Rate = activeRate ? state.Rate : AudioRules.Chorus.Rate_Default;
            properties.Chorus_Depth = activeDepth ? state.Depth : AudioRules.Chorus.Depth_Default;
            properties.Chorus_Feedback = activeFeedback ? state.Feedback : AudioRules.Chorus.Feedback_Default;
        }
        private static void GetAudioPitchShifter(ref AudioPitchShifterState state,
            ref AudioProperties properties, ref FixedBitArray64 mask)
        {
            var activeMixLevel = state.IsActive();
            var activePitch = HasDiff(state.Pitch, AudioRules.PitchShifter.Pitch_Default);
            var activeFFTSize = HasDiff(state.FFTSize, AudioRules.PitchShifter.FFTSize_Default);
            var activeOverlap = HasDiff(state.Overlap, AudioRules.PitchShifter.Overlap_Default);
            var activeMaxChannels = HasDiff(state.MaxChannels, AudioRules.PitchShifter.MaxChannels_Default);
            
            mask.Set(AudioGameStatic.Index_PitchShifter_MixLevel, activeMixLevel);
            mask.Set(AudioGameStatic.Index_PitchShifter_Pitch, activePitch);
            mask.Set(AudioGameStatic.Index_PitchShifter_FFTSize, activeFFTSize);
            mask.Set(AudioGameStatic.Index_PitchShifter_Overlap, activeOverlap);
            mask.Set(AudioGameStatic.Index_PitchShifter_MaxChannels, activeMaxChannels);
            
            properties.PitchShifter_MixLevel = activeMixLevel ? state.MixLevel : AudioRules.MixLevel_Default;
            properties.PitchShifter_Pitch = activePitch ? state.Pitch : AudioRules.PitchShifter.Pitch_Default;
            properties.PitchShifter_FFTSize = activeFFTSize ? state.FFTSize : AudioRules.PitchShifter.FFTSize_Default;
            properties.PitchShifter_Overlap = activeOverlap ? state.Overlap : AudioRules.PitchShifter.Overlap_Default;
            properties.PitchShifter_MaxChannels = activeMaxChannels ? state.MaxChannels : AudioRules.PitchShifter.MaxChannels_Default;
        }
        private static void GetAudioDistortion(ref AudioDistortionState state,
            ref AudioProperties properties, ref FixedBitArray64 mask)
        {
            var activeMixLevel = state.IsActive();
            var activeLevel = HasDiff(state.Level, AudioRules.Distortion.Level_Default);
            
            mask.Set(AudioGameStatic.Index_Distortion_MixLevel, activeMixLevel);
            mask.Set(AudioGameStatic.Index_Distortion_Level, activeLevel);
            
            properties.Distortion_MixLevel = activeMixLevel ? state.MixLevel : AudioRules.MixLevel_Default;
            properties.Distortion_Level = activeLevel ? state.Level : AudioRules.Distortion.Level_Default;
        }
        private static void GetAudioFlange(ref AudioFlangeState state,
            ref AudioProperties properties, ref FixedBitArray64 mask)
        {
            var activeMixLevel = state.IsActive();
            var activeDryMix = HasDiff(state.DryMix, AudioRules.Flange.DryMix_Default);
            var activeWetMix = HasDiff(state.WetMix, AudioRules.Flange.WetMix_Default);
            var activeDepth = HasDiff(state.Depth, AudioRules.Flange.Depth_Default);
            var activeRate = HasDiff(state.Rate, AudioRules.Flange.Rate_Default);
            
            mask.Set(AudioGameStatic.Index_Flange_MixLevel, activeMixLevel);
            mask.Set(AudioGameStatic.Index_Flange_DryMix, activeDryMix);
            mask.Set(AudioGameStatic.Index_Flange_WetMix, activeWetMix);
            mask.Set(AudioGameStatic.Index_Flange_Depth, activeDepth);
            mask.Set(AudioGameStatic.Index_Flange_Rate, activeRate);
            
            properties.Flange_MixLevel = activeMixLevel ? state.MixLevel : AudioRules.MixLevel_Default;
            properties.Flange_DryMix = activeDryMix ? state.DryMix : AudioRules.Flange.DryMix_Default;
            properties.Flange_WetMix = activeWetMix ? state.WetMix : AudioRules.Flange.WetMix_Default;
            properties.Flange_Depth = activeDepth ? state.Depth : AudioRules.Flange.Depth_Default;
            properties.Flange_Rate = activeRate ? state.Rate : AudioRules.Flange.Rate_Default;
        }
        private static void GetAudioCompressor(ref AudioCompressorState state,
            ref AudioProperties properties, ref FixedBitArray64 mask)
        {
            var activeMixLevel = state.IsActive();
            var activeThreshold = HasDiff(state.Threshold, AudioRules.Compressor.Threshold_Default);
            var activeAttack = HasDiff(state.Attack, AudioRules.Compressor.Attack_Default);
            var activeRelease = HasDiff(state.Release, AudioRules.Compressor.Release_Default);
            var activeMakeUpGain = HasDiff(state.MakeUpGain, AudioRules.Compressor.MakeUpGain_Default);
            
            mask.Set(AudioGameStatic.Index_Compressor_MixLevel, activeMixLevel);
            mask.Set(AudioGameStatic.Index_Compressor_Threshold, activeThreshold);
            mask.Set(AudioGameStatic.Index_Compressor_Attack, activeAttack);
            mask.Set(AudioGameStatic.Index_Compressor_Release, activeRelease);
            mask.Set(AudioGameStatic.Index_Compressor_MakeUpGain, activeMakeUpGain);
            
            properties.Compressor_MixLevel = activeMixLevel ? state.MixLevel : AudioRules.MixLevel_Default;
            properties.Compressor_Threshold = activeThreshold ? state.Threshold : AudioRules.Compressor.Threshold_Default;
            properties.Compressor_Attack = activeAttack ? state.Attack : AudioRules.Compressor.Attack_Default;
            properties.Compressor_Release = activeRelease ? state.Release : AudioRules.Compressor.Release_Default;
            properties.Compressor_MakeUpGain = activeMakeUpGain ? state.MakeUpGain : AudioRules.Compressor.MakeUpGain_Default;
        }
        private static void GetAudioNormalize(ref AudioNormalizeState state,
            ref AudioProperties properties, ref FixedBitArray64 mask)
        {
            var activeMixLevel = state.IsActive();
            var activeFadeInTime = HasDiff(state.FadeInTime, AudioRules.Normalize.FadeInTime_Default);
            var activeLowestVolume = HasDiff(state.LowestVolume, AudioRules.Normalize.LowestVolume_Default);
            var activeMaximumAmp = HasDiff(state.MaximumAmp, AudioRules.Normalize.MaximumAmp_Default);
            
            mask.Set(AudioGameStatic.Index_Normalize_MixLevel, activeMixLevel);
            mask.Set(AudioGameStatic.Index_Normalize_FadeInTime, activeFadeInTime);
            mask.Set(AudioGameStatic.Index_Normalize_LowestVolume, activeLowestVolume);
            mask.Set(AudioGameStatic.Index_Normalize_MaximumAmp, activeMaximumAmp);
            
            properties.Normalize_MixLevel = activeMixLevel ? state.MixLevel : AudioRules.MixLevel_Default;
            properties.Normalize_FadeInTime = activeFadeInTime ? state.FadeInTime : AudioRules.Normalize.FadeInTime_Default;
            properties.Normalize_LowestVolume = activeLowestVolume ? state.LowestVolume : AudioRules.Normalize.LowestVolume_Default;
            properties.Normalize_MaximumAmp = activeMaximumAmp ? state.MaximumAmp : AudioRules.Normalize.MaximumAmp_Default;
        }
        private static void GetAudioParamEQ(ref AudioParamEQState state,
            ref AudioProperties properties, ref FixedBitArray64 mask)
        {
            var activeMixLevel = state.IsActive();
            var activeCenterFreq = HasDiff(state.CenterFreq, AudioRules.ParamEQ.CenterFreq_Default);
            var activeOctaveRange = HasDiff(state.OctaveRange, AudioRules.ParamEQ.OctaveRange_Default);
            var activeFrequencyGain = HasDiff(state.FrequencyGain, AudioRules.ParamEQ.FrequencyGain_Default);
            
            mask.Set(AudioGameStatic.Index_ParamEQ_MixLevel, activeMixLevel);
            mask.Set(AudioGameStatic.Index_ParamEQ_CenterFreq, activeCenterFreq);
            mask.Set(AudioGameStatic.Index_ParamEQ_OctaveRange, activeOctaveRange);
            mask.Set(AudioGameStatic.Index_ParamEQ_FrequencyGain, activeFrequencyGain);
            
            properties.ParamEQ_MixLevel = activeMixLevel ? state.MixLevel : AudioRules.MixLevel_Default;
            properties.ParamEQ_CenterFreq = activeCenterFreq ? state.CenterFreq : AudioRules.ParamEQ.CenterFreq_Default;
            properties.ParamEQ_OctaveRange = activeOctaveRange ? state.OctaveRange : AudioRules.ParamEQ.OctaveRange_Default;
            properties.ParamEQ_FrequencyGain = activeFrequencyGain ? state.FrequencyGain : AudioRules.ParamEQ.FrequencyGain_Default;
        }

        private static bool HasDiff(float a, float b) => !UtilsMath.Approximately(a, b);
    }
}