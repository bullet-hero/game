// ReSharper disable InconsistentNaming
namespace BH.Core.Utils
{
    public static class AudioGameStatic
    {
        // -----------------------------------------------------------------------------
        // Names (for mixer)
        // -----------------------------------------------------------------------------
        
        public const string Pitch = nameof(Pitch);
        public const string Volume = nameof(Volume);
        
        public const string Lowpass_MixLevel = nameof(Lowpass_MixLevel);
        public const string Lowpass_CutoffFreq = nameof(Lowpass_CutoffFreq);
        
        public const string Highpass_MixLevel = nameof(Highpass_MixLevel);
        public const string Highpass_CutoffFreq = nameof(Highpass_CutoffFreq);
        
        public const string Echo_MixLevel = nameof(Echo_MixLevel);
        public const string Echo_Delay = nameof(Echo_Delay);
        public const string Echo_Decay = nameof(Echo_Decay);
        public const string Echo_MaxChannels = nameof(Echo_MaxChannels);
        public const string Echo_DryMix = nameof(Echo_DryMix);
        public const string Echo_WetMix = nameof(Echo_WetMix);
        
        public const string SFXReverb_MixLevel = nameof(SFXReverb_MixLevel);
        public const string SFXReverb_DryLevel = nameof(SFXReverb_DryLevel);
        public const string SFXReverb_Room = nameof(SFXReverb_Room);
        public const string SFXReverb_RoomHF = nameof(SFXReverb_RoomHF);
        public const string SFXReverb_RoomLF = nameof(SFXReverb_RoomLF);
        public const string SFXReverb_DecayTime = nameof(SFXReverb_DecayTime);
        public const string SFXReverb_DecayHFRatio = nameof(SFXReverb_DecayHFRatio);
        public const string SFXReverb_Reflections = nameof(SFXReverb_Reflections);
        public const string SFXReverb_ReflectDelay = nameof(SFXReverb_ReflectDelay);
        public const string SFXReverb_Reverb = nameof(SFXReverb_Reverb);
        public const string SFXReverb_ReverbDelay = nameof(SFXReverb_ReverbDelay);
        public const string SFXReverb_Diffusion = nameof(SFXReverb_Diffusion);
        public const string SFXReverb_Density = nameof(SFXReverb_Density);
        public const string SFXReverb_HFReference = nameof(SFXReverb_HFReference);
        public const string SFXReverb_LFReference = nameof(SFXReverb_LFReference);
        
        public const string Chorus_MixLevel = nameof(Chorus_MixLevel);
        public const string Chorus_DryMix = nameof(Chorus_DryMix);
        public const string Chorus_WetMixTap1 = nameof(Chorus_WetMixTap1);
        public const string Chorus_WetMixTap2 = nameof(Chorus_WetMixTap2);
        public const string Chorus_WetMixTap3 = nameof(Chorus_WetMixTap3);
        public const string Chorus_Delay = nameof(Chorus_Delay);
        public const string Chorus_Rate = nameof(Chorus_Rate);
        public const string Chorus_Depth = nameof(Chorus_Depth);
        public const string Chorus_Feedback = nameof(Chorus_Feedback);
        
        public const string PitchShifter_MixLevel = nameof(PitchShifter_MixLevel);
        public const string PitchShifter_Pitch = nameof(PitchShifter_Pitch);
        public const string PitchShifter_FFTSize = nameof(PitchShifter_FFTSize);
        public const string PitchShifter_Overlap = nameof(PitchShifter_Overlap);
        public const string PitchShifter_MaxChannels = nameof(PitchShifter_MaxChannels);
        
        public const string Distortion_MixLevel = nameof(Distortion_MixLevel);
        public const string Distortion_Level = nameof(Distortion_Level);
        
        public const string Flange_MixLevel = nameof(Flange_MixLevel);
        public const string Flange_DryMix = nameof(Flange_DryMix);
        public const string Flange_WetMix = nameof(Flange_WetMix);
        public const string Flange_Depth = nameof(Flange_Depth);
        public const string Flange_Rate = nameof(Flange_Rate);
        
        public const string Compressor_MixLevel = nameof(Compressor_MixLevel);
        public const string Compressor_Threshold = nameof(Compressor_Threshold);
        public const string Compressor_Attack = nameof(Compressor_Attack);
        public const string Compressor_Release = nameof(Compressor_Release);
        public const string Compressor_MakeUpGain = nameof(Compressor_MakeUpGain);
        
        public const string Normalize_MixLevel = nameof(Normalize_MixLevel);
        public const string Normalize_FadeInTime = nameof(Normalize_FadeInTime);
        public const string Normalize_LowestVolume = nameof(Normalize_LowestVolume);
        public const string Normalize_MaximumAmp = nameof(Normalize_MaximumAmp);
        
        public const string ParamEQ_MixLevel = nameof(ParamEQ_MixLevel);
        public const string ParamEQ_CenterFreq = nameof(ParamEQ_CenterFreq);
        public const string ParamEQ_OctaveRange = nameof(ParamEQ_OctaveRange);
        public const string ParamEQ_FrequencyGain = nameof(ParamEQ_FrequencyGain);
        
        // -----------------------------------------------------------------------------
        // Indexes
        // -----------------------------------------------------------------------------
        
        // public const int Index_Pitch =  00;
        // public const int Index_Volume = 01;
        
        public const int Index_Lowpass_MixLevel =   00;
        public const int Index_Lowpass_CutoffFreq = 01;
        
        public const int Index_Highpass_MixLevel =   02;
        public const int Index_Highpass_CutoffFreq = 03;
        
        public const int Index_Echo_MixLevel =    04;
        public const int Index_Echo_Delay =       05;
        public const int Index_Echo_Decay =       06;
        public const int Index_Echo_MaxChannels = 07;
        public const int Index_Echo_DryMix =      08;
        public const int Index_Echo_WetMix =      09;
        
        public const int Index_SFXReverb_MixLevel =     10;
        public const int Index_SFXReverb_DryLevel =     11;
        public const int Index_SFXReverb_Room =         12;
        public const int Index_SFXReverb_RoomHF =       13;
        public const int Index_SFXReverb_RoomLF =       14;
        public const int Index_SFXReverb_DecayTime =    15;
        public const int Index_SFXReverb_DecayHFRatio = 16;
        public const int Index_SFXReverb_Reflections =  17;
        public const int Index_SFXReverb_ReflectDelay = 18;
        public const int Index_SFXReverb_Reverb =       19;
        public const int Index_SFXReverb_ReverbDelay =  20;
        public const int Index_SFXReverb_Diffusion =    21;
        public const int Index_SFXReverb_Density =      22;
        public const int Index_SFXReverb_HFReference =  23;
        public const int Index_SFXReverb_LFReference =  24;
        
        public const int Index_Chorus_MixLevel =   25;
        public const int Index_Chorus_DryMix =     26;
        public const int Index_Chorus_WetMixTap1 = 27;
        public const int Index_Chorus_WetMixTap2 = 28;
        public const int Index_Chorus_WetMixTap3 = 29;
        public const int Index_Chorus_Delay =      30;
        public const int Index_Chorus_Rate =       31;
        public const int Index_Chorus_Depth =      32;
        public const int Index_Chorus_Feedback =   33;
        
        public const int Index_PitchShifter_MixLevel =    34;
        public const int Index_PitchShifter_Pitch =       35;
        public const int Index_PitchShifter_FFTSize =     36;
        public const int Index_PitchShifter_Overlap =     37;
        public const int Index_PitchShifter_MaxChannels = 38;
        
        public const int Index_Distortion_MixLevel = 39;
        public const int Index_Distortion_Level =    40;
        
        public const int Index_Flange_MixLevel = 41;
        public const int Index_Flange_DryMix =   42;
        public const int Index_Flange_WetMix =   43;
        public const int Index_Flange_Depth =    44;
        public const int Index_Flange_Rate =     45;
        
        public const int Index_Compressor_MixLevel =   46;
        public const int Index_Compressor_Threshold =  47;
        public const int Index_Compressor_Attack =     48;
        public const int Index_Compressor_Release =    49;
        public const int Index_Compressor_MakeUpGain = 50;
        
        public const int Index_Normalize_MixLevel =     51;
        public const int Index_Normalize_FadeInTime =   52;
        public const int Index_Normalize_LowestVolume = 53;
        public const int Index_Normalize_MaximumAmp =   54;
        
        public const int Index_ParamEQ_MixLevel =      55;
        public const int Index_ParamEQ_CenterFreq =    56;
        public const int Index_ParamEQ_OctaveRange =   57;
        public const int Index_ParamEQ_FrequencyGain = 58;
        
        // -----------------------------------------------------------------------------
        // Properties
        // -----------------------------------------------------------------------------
        
        public const int UserPropertyCount = 59;
        public const int UserPropertyCountToAlloc = 64; // to prevent cache misses

        public static readonly AudioProperty[] Properties = new AudioProperty[UserPropertyCount]
        {
            new(Lowpass_MixLevel, Index_Lowpass_MixLevel),
            new(Lowpass_CutoffFreq, Index_Lowpass_CutoffFreq),
            
            new(Highpass_MixLevel, Index_Highpass_MixLevel),
            new(Highpass_CutoffFreq, Index_Highpass_CutoffFreq),
            
            new(Echo_MixLevel, Index_Echo_MixLevel),
            new(Echo_Delay, Index_Echo_Delay),
            new(Echo_Decay, Index_Echo_Decay),
            new(Echo_MaxChannels, Index_Echo_MaxChannels),
            new(Echo_DryMix, Index_Echo_DryMix),
            new(Echo_WetMix, Index_Echo_WetMix),
            
            new(SFXReverb_MixLevel, Index_SFXReverb_MixLevel),
            new(SFXReverb_DryLevel, Index_SFXReverb_DryLevel),
            new(SFXReverb_Room, Index_SFXReverb_Room),
            new(SFXReverb_RoomHF, Index_SFXReverb_RoomHF),
            new(SFXReverb_RoomLF, Index_SFXReverb_RoomLF),
            new(SFXReverb_DecayTime, Index_SFXReverb_DecayTime),
            new(SFXReverb_DecayHFRatio, Index_SFXReverb_DecayHFRatio),
            new(SFXReverb_Reflections, Index_SFXReverb_Reflections),
            new(SFXReverb_ReflectDelay, Index_SFXReverb_ReflectDelay),
            new(SFXReverb_Reverb, Index_SFXReverb_Reverb),
            new(SFXReverb_ReverbDelay, Index_SFXReverb_ReverbDelay),
            new(SFXReverb_Diffusion, Index_SFXReverb_Diffusion),
            new(SFXReverb_Density, Index_SFXReverb_Density),
            new(SFXReverb_HFReference, Index_SFXReverb_HFReference),
            new(SFXReverb_LFReference, Index_SFXReverb_LFReference),
            
            new(Chorus_MixLevel, Index_Chorus_MixLevel),
            new(Chorus_DryMix, Index_Chorus_DryMix),
            new(Chorus_WetMixTap1, Index_Chorus_WetMixTap1),
            new(Chorus_WetMixTap2, Index_Chorus_WetMixTap2),
            new(Chorus_WetMixTap3, Index_Chorus_WetMixTap3),
            new(Chorus_Delay, Index_Chorus_Delay),
            new(Chorus_Rate, Index_Chorus_Rate),
            new(Chorus_Depth, Index_Chorus_Depth),
            new(Chorus_Feedback, Index_Chorus_Feedback),
            
            new(PitchShifter_MixLevel, Index_PitchShifter_MixLevel),
            new(PitchShifter_Pitch, Index_PitchShifter_Pitch),
            new(PitchShifter_FFTSize, Index_PitchShifter_FFTSize),
            new(PitchShifter_Overlap, Index_PitchShifter_Overlap),
            new(PitchShifter_MaxChannels, Index_PitchShifter_MaxChannels),
            
            new(Distortion_MixLevel, Index_Distortion_MixLevel),
            new(Distortion_Level, Index_Distortion_Level),
            
            new(Flange_MixLevel, Index_Flange_MixLevel),
            new(Flange_DryMix, Index_Flange_DryMix),
            new(Flange_WetMix, Index_Flange_WetMix),
            new(Flange_Depth, Index_Flange_Depth),
            new(Flange_Rate, Index_Flange_Rate),
            
            new(Compressor_MixLevel, Index_Compressor_MixLevel),
            new(Compressor_Threshold, Index_Compressor_Threshold),
            new(Compressor_Attack, Index_Compressor_Attack),
            new(Compressor_Release, Index_Compressor_Release),
            new(Compressor_MakeUpGain, Index_Compressor_MakeUpGain),
            
            new(Normalize_MixLevel, Index_Normalize_MixLevel),
            new(Normalize_FadeInTime, Index_Normalize_FadeInTime),
            new(Normalize_LowestVolume, Index_Normalize_LowestVolume),
            new(Normalize_MaximumAmp, Index_Normalize_MaximumAmp),
            
            new(ParamEQ_MixLevel, Index_ParamEQ_MixLevel),
            new(ParamEQ_CenterFreq, Index_ParamEQ_CenterFreq),
            new(ParamEQ_OctaveRange, Index_ParamEQ_OctaveRange),
            new(ParamEQ_FrequencyGain, Index_ParamEQ_FrequencyGain),
        };
    }

    public readonly struct AudioProperty
    {
        public readonly string Name;
        public readonly int Index;

        public AudioProperty(string name, int index)
        {
            Name = name;
            Index = index;
        }
    }
}