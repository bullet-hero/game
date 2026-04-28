using BH.Player.Models.Audio;
using BH.Player.Models.Effects;
using BH.Shared.Collections;
using BHSDK.Models;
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
            var activeCutoffFreq = HasDiff(state.CutoffFreq, AudioStatic.Lowpass_CutoffFreqDefault);
            
            mask.Set(AudioGameStatic.Index_Lowpass_MixLevel, activeMixLevel);
            mask.Set(AudioGameStatic.Index_Lowpass_CutoffFreq, activeCutoffFreq);
            
            properties.Lowpass_MixLevel = activeMixLevel ? state.MixLevel : AudioStatic.MixLevelDefault;
            properties.Lowpass_CutoffFreq = activeCutoffFreq ? state.CutoffFreq : AudioStatic.Lowpass_CutoffFreqDefault;
        }
        private static void GetAudioHighpass(ref AudioHighpassState state,
            ref AudioProperties properties, ref FixedBitArray64 mask)
        {
            var activeMixLevel = state.IsActive();
            var activeCutoffFreq = HasDiff(state.CutoffFreq, AudioStatic.Highpass_CutoffFreqDefault);
            
            mask.Set(AudioGameStatic.Index_Highpass_MixLevel, activeMixLevel);
            mask.Set(AudioGameStatic.Index_Highpass_CutoffFreq, activeCutoffFreq);
            
            properties.Highpass_MixLevel = activeMixLevel ? state.MixLevel : AudioStatic.MixLevelDefault;
            properties.Highpass_CutoffFreq = activeCutoffFreq ? state.CutoffFreq : AudioStatic.Highpass_CutoffFreqDefault;
        }
        private static void GetAudioEcho(ref AudioEchoState state,
            ref AudioProperties properties, ref FixedBitArray64 mask)
        {
            var activeMixLevel = state.IsActive();
            var activeDelay = HasDiff(state.Delay, AudioStatic.Echo_DelayDefault);
            var activeDecay = HasDiff(state.Decay, AudioStatic.Echo_DecayDefault);
            var activeMaxChannels = HasDiff(state.MaxChannels, AudioStatic.Echo_MaxChannelsDefault);
            var activeDryMix = HasDiff(state.DryMix, AudioStatic.Echo_DryMixDefault);
            var activeWetMix = HasDiff(state.WetMix, AudioStatic.Echo_WetMixDefault);
            
            mask.Set(AudioGameStatic.Index_Echo_MixLevel, activeMixLevel);
            mask.Set(AudioGameStatic.Index_Echo_Delay, activeDelay);
            mask.Set(AudioGameStatic.Index_Echo_Decay, activeDecay);
            mask.Set(AudioGameStatic.Index_Echo_MaxChannels, activeMaxChannels);
            mask.Set(AudioGameStatic.Index_Echo_DryMix, activeDryMix);
            mask.Set(AudioGameStatic.Index_Echo_WetMix, activeWetMix);
            
            properties.Echo_MixLevel = activeMixLevel ? state.MixLevel : AudioStatic.MixLevelDefault;
            properties.Echo_Delay = activeDelay ? state.Delay : AudioStatic.Echo_DelayDefault;
            properties.Echo_Decay = activeDecay ? state.Decay : AudioStatic.Echo_DecayDefault;
            properties.Echo_MaxChannels = activeMaxChannels ? state.MaxChannels : AudioStatic.Echo_MaxChannelsDefault;
            properties.Echo_DryMix = activeDryMix ? state.DryMix : AudioStatic.Echo_DryMixDefault;
            properties.Echo_WetMix = activeWetMix ? state.WetMix : AudioStatic.Echo_WetMixDefault;
        }
        private static void GetAudioReverb(ref AudioReverbState state,
            ref AudioProperties properties, ref FixedBitArray64 mask)
        {
            var activeMixLevel = state.IsActive();
            var activeDryLevel = HasDiff(state.DryLevel, AudioStatic.Reverb_DryLevelDefault);
            var activeRoom = HasDiff(state.Room, AudioStatic.Reverb_RoomDefault);
            var activeRoomHF = HasDiff(state.RoomHF, AudioStatic.Reverb_RoomHFDefault);
            var activeRoomLF = HasDiff(state.RoomLF, AudioStatic.Reverb_RoomLFDefault);
            var activeDecayTime = HasDiff(state.DecayTime, AudioStatic.Reverb_DecayTimeDefault);
            var activeDecayHFRatio = HasDiff(state.DecayHFRatio, AudioStatic.Reverb_DecayHFRatioDefault);
            var activeReflections = HasDiff(state.Reflections, AudioStatic.Reverb_ReflectionsDefault);
            var activeReflectDelay = HasDiff(state.ReflectDelay, AudioStatic.Reverb_ReflectDelayDefault);
            var activeReverb = HasDiff(state.Reverb, AudioStatic.Reverb_ReverbDefault);
            var activeReverbDelay = HasDiff(state.ReverbDelay, AudioStatic.Reverb_ReverbDelayDefault);
            var activeDiffusion = HasDiff(state.Diffusion, AudioStatic.Reverb_DiffusionDefault);
            var activeDensity = HasDiff(state.Density, AudioStatic.Reverb_DensityDefault);
            var activeHFReference = HasDiff(state.HFReference, AudioStatic.Reverb_HFReferenceDefault);
            var activeLFReference = HasDiff(state.LFReference, AudioStatic.Reverb_LFReferenceDefault);
            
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
            
            properties.Reverb_MixLevel = activeMixLevel ? state.MixLevel : AudioStatic.MixLevelDefault;
            properties.Reverb_DryLevel = activeDryLevel ? state.DryLevel : AudioStatic.Reverb_DryLevelDefault;
            properties.Reverb_Room = activeRoom ? state.Room : AudioStatic.Reverb_RoomDefault;
            properties.Reverb_RoomHF = activeRoomHF ? state.RoomHF : AudioStatic.Reverb_RoomHFDefault;
            properties.Reverb_RoomLF = activeRoomLF ? state.RoomLF : AudioStatic.Reverb_RoomLFDefault;
            properties.Reverb_DecayTime = activeDecayTime ? state.DecayTime : AudioStatic.Reverb_DecayTimeDefault;
            properties.Reverb_DecayHFRatio = activeDecayHFRatio ? state.DecayHFRatio : AudioStatic.Reverb_DecayHFRatioDefault;
            properties.Reverb_Reflections = activeReflections ? state.Reflections : AudioStatic.Reverb_ReflectionsDefault;
            properties.Reverb_ReflectDelay = activeReflectDelay ? state.ReflectDelay : AudioStatic.Reverb_ReflectDelayDefault;
            properties.Reverb_Reverb = activeReverb ? state.Reverb : AudioStatic.Reverb_ReverbDefault;
            properties.Reverb_ReverbDelay = activeReverbDelay ? state.ReverbDelay : AudioStatic.Reverb_ReverbDelayDefault;
            properties.Reverb_Diffusion = activeDiffusion ? state.Diffusion : AudioStatic.Reverb_DiffusionDefault;
            properties.Reverb_Density = activeDensity ? state.Density : AudioStatic.Reverb_DensityDefault;
            properties.Reverb_HFReference = activeHFReference ? state.HFReference : AudioStatic.Reverb_HFReferenceDefault;
            properties.Reverb_LFReference = activeLFReference ? state.LFReference : AudioStatic.Reverb_LFReferenceDefault;
        }
        private static void GetAudioChorus(ref AudioChorusState state,
            ref AudioProperties properties, ref FixedBitArray64 mask)
        {
            var activeMixLevel = state.IsActive();
            var activeDryMix = HasDiff(state.DryMix, AudioStatic.Chorus_DryMixDefault);
            var activeWetMixTap1 = HasDiff(state.WetMixTap1, AudioStatic.Chorus_WetMixTap1Default);
            var activeWetMixTap2 = HasDiff(state.WetMixTap2, AudioStatic.Chorus_WetMixTap2Default);
            var activeWetMixTap3 = HasDiff(state.WetMixTap3, AudioStatic.Chorus_WetMixTap3Default);
            var activeDelay = HasDiff(state.Delay, AudioStatic.Chorus_DelayDefault);
            var activeRate = HasDiff(state.Rate, AudioStatic.Chorus_RateDefault);
            var activeDepth = HasDiff(state.Depth, AudioStatic.Chorus_DepthDefault);
            var activeFeedback = HasDiff(state.Feedback, AudioStatic.Chorus_FeedbackDefault);
            
            mask.Set(AudioGameStatic.Index_Chorus_MixLevel, activeMixLevel);
            mask.Set(AudioGameStatic.Index_Chorus_DryMix, activeDryMix);
            mask.Set(AudioGameStatic.Index_Chorus_WetMixTap1, activeWetMixTap1);
            mask.Set(AudioGameStatic.Index_Chorus_WetMixTap2, activeWetMixTap2);
            mask.Set(AudioGameStatic.Index_Chorus_WetMixTap3, activeWetMixTap3);
            mask.Set(AudioGameStatic.Index_Chorus_Delay, activeDelay);
            mask.Set(AudioGameStatic.Index_Chorus_Rate, activeRate);
            mask.Set(AudioGameStatic.Index_Chorus_Depth, activeDepth);
            mask.Set(AudioGameStatic.Index_Chorus_Feedback, activeFeedback);
            
            properties.Chorus_MixLevel = activeMixLevel ? state.MixLevel : AudioStatic.MixLevelDefault;
            properties.Chorus_DryMix = activeDryMix ? state.DryMix : AudioStatic.Chorus_DryMixDefault;
            properties.Chorus_WetMixTap1 = activeWetMixTap1 ? state.WetMixTap1 : AudioStatic.Chorus_WetMixTap1Default;
            properties.Chorus_WetMixTap2 = activeWetMixTap2 ? state.WetMixTap2 : AudioStatic.Chorus_WetMixTap2Default;
            properties.Chorus_WetMixTap3 = activeWetMixTap3 ? state.WetMixTap3 : AudioStatic.Chorus_WetMixTap3Default;
            properties.Chorus_Delay = activeDelay ? state.Delay : AudioStatic.Chorus_DelayDefault;
            properties.Chorus_Rate = activeRate ? state.Rate : AudioStatic.Chorus_RateDefault;
            properties.Chorus_Depth = activeDepth ? state.Depth : AudioStatic.Chorus_DepthDefault;
            properties.Chorus_Feedback = activeFeedback ? state.Feedback : AudioStatic.Chorus_FeedbackDefault;
        }
        private static void GetAudioPitchShifter(ref AudioPitchShifterState state,
            ref AudioProperties properties, ref FixedBitArray64 mask)
        {
            var activeMixLevel = state.IsActive();
            var activePitch = HasDiff(state.Pitch, AudioStatic.PitchShifter_PitchDefault);
            var activeFFTSize = HasDiff(state.FFTSize, AudioStatic.PitchShifter_FFTSizeDefault);
            var activeOverlap = HasDiff(state.Overlap, AudioStatic.PitchShifter_OverlapDefault);
            var activeMaxChannels = HasDiff(state.MaxChannels, AudioStatic.PitchShifter_MaxChannelsDefault);
            
            mask.Set(AudioGameStatic.Index_PitchShifter_MixLevel, activeMixLevel);
            mask.Set(AudioGameStatic.Index_PitchShifter_Pitch, activePitch);
            mask.Set(AudioGameStatic.Index_PitchShifter_FFTSize, activeFFTSize);
            mask.Set(AudioGameStatic.Index_PitchShifter_Overlap, activeOverlap);
            mask.Set(AudioGameStatic.Index_PitchShifter_MaxChannels, activeMaxChannels);
            
            properties.PitchShifter_MixLevel = activeMixLevel ? state.MixLevel : AudioStatic.MixLevelDefault;
            properties.PitchShifter_Pitch = activePitch ? state.Pitch : AudioStatic.PitchShifter_PitchDefault;
            properties.PitchShifter_FFTSize = activeFFTSize ? state.FFTSize : AudioStatic.PitchShifter_FFTSizeDefault;
            properties.PitchShifter_Overlap = activeOverlap ? state.Overlap : AudioStatic.PitchShifter_OverlapDefault;
            properties.PitchShifter_MaxChannels = activeMaxChannels ? state.MaxChannels : AudioStatic.PitchShifter_MaxChannelsDefault;
        }
        private static void GetAudioDistortion(ref AudioDistortionState state,
            ref AudioProperties properties, ref FixedBitArray64 mask)
        {
            var activeMixLevel = state.IsActive();
            var activeLevel = HasDiff(state.Level, AudioStatic.Distortion_LevelDefault);
            
            mask.Set(AudioGameStatic.Index_Distortion_MixLevel, activeMixLevel);
            mask.Set(AudioGameStatic.Index_Distortion_Level, activeLevel);
            
            properties.Distortion_MixLevel = activeMixLevel ? state.MixLevel : AudioStatic.MixLevelDefault;
            properties.Distortion_Level = activeLevel ? state.Level : AudioStatic.Distortion_LevelDefault;
        }
        private static void GetAudioFlange(ref AudioFlangeState state,
            ref AudioProperties properties, ref FixedBitArray64 mask)
        {
            var activeMixLevel = state.IsActive();
            var activeDryMix = HasDiff(state.DryMix, AudioStatic.Flange_DryMixDefault);
            var activeWetMix = HasDiff(state.WetMix, AudioStatic.Flange_WetMixDefault);
            var activeDepth = HasDiff(state.Depth, AudioStatic.Flange_DepthDefault);
            var activeRate = HasDiff(state.Rate, AudioStatic.Flange_RateDefault);
            
            mask.Set(AudioGameStatic.Index_Flange_MixLevel, activeMixLevel);
            mask.Set(AudioGameStatic.Index_Flange_DryMix, activeDryMix);
            mask.Set(AudioGameStatic.Index_Flange_WetMix, activeWetMix);
            mask.Set(AudioGameStatic.Index_Flange_Depth, activeDepth);
            mask.Set(AudioGameStatic.Index_Flange_Rate, activeRate);
            
            properties.Flange_MixLevel = activeMixLevel ? state.MixLevel : AudioStatic.MixLevelDefault;
            properties.Flange_DryMix = activeDryMix ? state.DryMix : AudioStatic.Flange_DryMixDefault;
            properties.Flange_WetMix = activeWetMix ? state.WetMix : AudioStatic.Flange_WetMixDefault;
            properties.Flange_Depth = activeDepth ? state.Depth : AudioStatic.Flange_DepthDefault;
            properties.Flange_Rate = activeRate ? state.Rate : AudioStatic.Flange_RateDefault;
        }
        private static void GetAudioCompressor(ref AudioCompressorState state,
            ref AudioProperties properties, ref FixedBitArray64 mask)
        {
            var activeMixLevel = state.IsActive();
            var activeThreshold = HasDiff(state.Threshold, AudioStatic.Compressor_ThresholdDefault);
            var activeAttack = HasDiff(state.Attack, AudioStatic.Compressor_AttackDefault);
            var activeRelease = HasDiff(state.Release, AudioStatic.Compressor_ReleaseDefault);
            var activeMakeUpGain = HasDiff(state.MakeUpGain, AudioStatic.Compressor_MakeUpGainDefault);
            
            mask.Set(AudioGameStatic.Index_Compressor_MixLevel, activeMixLevel);
            mask.Set(AudioGameStatic.Index_Compressor_Threshold, activeThreshold);
            mask.Set(AudioGameStatic.Index_Compressor_Attack, activeAttack);
            mask.Set(AudioGameStatic.Index_Compressor_Release, activeRelease);
            mask.Set(AudioGameStatic.Index_Compressor_MakeUpGain, activeMakeUpGain);
            
            properties.Compressor_MixLevel = activeMixLevel ? state.MixLevel : AudioStatic.MixLevelDefault;
            properties.Compressor_Threshold = activeThreshold ? state.Threshold : AudioStatic.Compressor_ThresholdDefault;
            properties.Compressor_Attack = activeAttack ? state.Attack : AudioStatic.Compressor_AttackDefault;
            properties.Compressor_Release = activeRelease ? state.Release : AudioStatic.Compressor_ReleaseDefault;
            properties.Compressor_MakeUpGain = activeMakeUpGain ? state.MakeUpGain : AudioStatic.Compressor_MakeUpGainDefault;
        }
        private static void GetAudioNormalize(ref AudioNormalizeState state,
            ref AudioProperties properties, ref FixedBitArray64 mask)
        {
            var activeMixLevel = state.IsActive();
            var activeFadeInTime = HasDiff(state.FadeInTime, AudioStatic.Normalize_FadeInTimeDefault);
            var activeLowestVolume = HasDiff(state.LowestVolume, AudioStatic.Normalize_LowestVolumeDefault);
            var activeMaximumAmp = HasDiff(state.MaximumAmp, AudioStatic.Normalize_MaximumAmpDefault);
            
            mask.Set(AudioGameStatic.Index_Normalize_MixLevel, activeMixLevel);
            mask.Set(AudioGameStatic.Index_Normalize_FadeInTime, activeFadeInTime);
            mask.Set(AudioGameStatic.Index_Normalize_LowestVolume, activeLowestVolume);
            mask.Set(AudioGameStatic.Index_Normalize_MaximumAmp, activeMaximumAmp);
            
            properties.Normalize_MixLevel = activeMixLevel ? state.MixLevel : AudioStatic.MixLevelDefault;
            properties.Normalize_FadeInTime = activeFadeInTime ? state.FadeInTime : AudioStatic.Normalize_FadeInTimeDefault;
            properties.Normalize_LowestVolume = activeLowestVolume ? state.LowestVolume : AudioStatic.Normalize_LowestVolumeDefault;
            properties.Normalize_MaximumAmp = activeMaximumAmp ? state.MaximumAmp : AudioStatic.Normalize_MaximumAmpDefault;
        }
        private static void GetAudioParamEQ(ref AudioParamEQState state,
            ref AudioProperties properties, ref FixedBitArray64 mask)
        {
            var activeMixLevel = state.IsActive();
            var activeCenterFreq = HasDiff(state.CenterFreq, AudioStatic.ParamEQ_CenterFreqDefault);
            var activeOctaveRange = HasDiff(state.OctaveRange, AudioStatic.ParamEQ_OctaveRangeDefault);
            var activeFrequencyGain = HasDiff(state.FrequencyGain, AudioStatic.ParamEQ_FrequencyGainDefault);
            
            mask.Set(AudioGameStatic.Index_ParamEQ_MixLevel, activeMixLevel);
            mask.Set(AudioGameStatic.Index_ParamEQ_CenterFreq, activeCenterFreq);
            mask.Set(AudioGameStatic.Index_ParamEQ_OctaveRange, activeOctaveRange);
            mask.Set(AudioGameStatic.Index_ParamEQ_FrequencyGain, activeFrequencyGain);
            
            properties.ParamEQ_MixLevel = activeMixLevel ? state.MixLevel : AudioStatic.MixLevelDefault;
            properties.ParamEQ_CenterFreq = activeCenterFreq ? state.CenterFreq : AudioStatic.ParamEQ_CenterFreqDefault;
            properties.ParamEQ_OctaveRange = activeOctaveRange ? state.OctaveRange : AudioStatic.ParamEQ_OctaveRangeDefault;
            properties.ParamEQ_FrequencyGain = activeFrequencyGain ? state.FrequencyGain : AudioStatic.ParamEQ_FrequencyGainDefault;
        }

        private static bool HasDiff(float a, float b) => !UtilsMath.Approximately(a, b);
    }
}