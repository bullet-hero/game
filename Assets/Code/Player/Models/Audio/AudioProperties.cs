// ReSharper disable InconsistentNaming

using System.Runtime.InteropServices;
using BH.Core.Utils;
using BH.Shared.Collections;

namespace BH.Player.Models.Audio
{
    [StructLayout(LayoutKind.Explicit, Size = ByteSize)]
    public struct AudioProperties
    {
        [FieldOffset(Offset_Lowpass_MixLevel)]   public float Lowpass_MixLevel;
        [FieldOffset(Offset_Lowpass_CutoffFreq)] public float Lowpass_CutoffFreq;
        
        [FieldOffset(Offset_Highpass_MixLevel)]   public float Highpass_MixLevel;
        [FieldOffset(Offset_Highpass_CutoffFreq)] public float Highpass_CutoffFreq;
        
        [FieldOffset(Offset_Echo_MixLevel)]    public float Echo_MixLevel;
        [FieldOffset(Offset_Echo_Delay)]       public float Echo_Delay;
        [FieldOffset(Offset_Echo_Decay)]       public float Echo_Decay;
        [FieldOffset(Offset_Echo_MaxChannels)] public float Echo_MaxChannels;
        [FieldOffset(Offset_Echo_DryMix)]      public float Echo_DryMix;
        [FieldOffset(Offset_Echo_WetMix)]      public float Echo_WetMix;
        
        [FieldOffset(Offset_Reverb_MixLevel)]     public float Reverb_MixLevel;
        [FieldOffset(Offset_Reverb_DryLevel)]     public float Reverb_DryLevel;
        [FieldOffset(Offset_Reverb_Room)]         public float Reverb_Room;
        [FieldOffset(Offset_Reverb_RoomHF)]       public float Reverb_RoomHF;
        [FieldOffset(Offset_Reverb_RoomLF)]       public float Reverb_RoomLF;
        [FieldOffset(Offset_Reverb_DecayTime)]    public float Reverb_DecayTime;
        [FieldOffset(Offset_Reverb_DecayHFRatio)] public float Reverb_DecayHFRatio;
        [FieldOffset(Offset_Reverb_Reflections)]  public float Reverb_Reflections;
        [FieldOffset(Offset_Reverb_ReflectDelay)] public float Reverb_ReflectDelay;
        [FieldOffset(Offset_Reverb_Reverb)]       public float Reverb_Reverb;
        [FieldOffset(Offset_Reverb_ReverbDelay)]  public float Reverb_ReverbDelay;
        [FieldOffset(Offset_Reverb_Diffusion)]    public float Reverb_Diffusion;
        [FieldOffset(Offset_Reverb_Density)]      public float Reverb_Density;
        [FieldOffset(Offset_Reverb_HFReference)]  public float Reverb_HFReference;
        [FieldOffset(Offset_Reverb_LFReference)]  public float Reverb_LFReference;
        
        [FieldOffset(Offset_Chorus_MixLevel)]   public float Chorus_MixLevel;
        [FieldOffset(Offset_Chorus_DryMix)]     public float Chorus_DryMix;
        [FieldOffset(Offset_Chorus_WetMixTap1)] public float Chorus_WetMixTap1;
        [FieldOffset(Offset_Chorus_WetMixTap2)] public float Chorus_WetMixTap2;
        [FieldOffset(Offset_Chorus_WetMixTap3)] public float Chorus_WetMixTap3;
        [FieldOffset(Offset_Chorus_Delay)]      public float Chorus_Delay;
        [FieldOffset(Offset_Chorus_Rate)]       public float Chorus_Rate;
        [FieldOffset(Offset_Chorus_Depth)]      public float Chorus_Depth;
        [FieldOffset(Offset_Chorus_Feedback)]   public float Chorus_Feedback;
        
        [FieldOffset(Offset_PitchShifter_MixLevel)]    public float PitchShifter_MixLevel;
        [FieldOffset(Offset_PitchShifter_Pitch)]       public float PitchShifter_Pitch;
        [FieldOffset(Offset_PitchShifter_FFTSize)]     public float PitchShifter_FFTSize;
        [FieldOffset(Offset_PitchShifter_Overlap)]     public float PitchShifter_Overlap;
        [FieldOffset(Offset_PitchShifter_MaxChannels)] public float PitchShifter_MaxChannels;
        
        [FieldOffset(Offset_Distortion_MixLevel)] public float Distortion_MixLevel;
        [FieldOffset(Offset_Distortion_Level)]    public float Distortion_Level;
        
        [FieldOffset(Offset_Flange_MixLevel)] public float Flange_MixLevel;
        [FieldOffset(Offset_Flange_DryMix)]   public float Flange_DryMix;
        [FieldOffset(Offset_Flange_WetMix)]   public float Flange_WetMix;
        [FieldOffset(Offset_Flange_Depth)]    public float Flange_Depth;
        [FieldOffset(Offset_Flange_Rate)]     public float Flange_Rate;
        
        [FieldOffset(Offset_Compressor_MixLevel)]   public float Compressor_MixLevel;
        [FieldOffset(Offset_Compressor_Threshold)]  public float Compressor_Threshold;
        [FieldOffset(Offset_Compressor_Attack)]     public float Compressor_Attack;
        [FieldOffset(Offset_Compressor_Release)]    public float Compressor_Release;
        [FieldOffset(Offset_Compressor_MakeUpGain)] public float Compressor_MakeUpGain;
        
        [FieldOffset(Offset_Normalize_MixLevel)]     public float Normalize_MixLevel;
        [FieldOffset(Offset_Normalize_FadeInTime)]   public float Normalize_FadeInTime;
        [FieldOffset(Offset_Normalize_LowestVolume)] public float Normalize_LowestVolume;
        [FieldOffset(Offset_Normalize_MaximumAmp)]   public float Normalize_MaximumAmp;
        
        [FieldOffset(Offset_ParamEQ_MixLevel)]      public float ParamEQ_MixLevel;
        [FieldOffset(Offset_ParamEQ_CenterFreq)]    public float ParamEQ_CenterFreq;
        [FieldOffset(Offset_ParamEQ_OctaveRange)]   public float ParamEQ_OctaveRange;
        [FieldOffset(Offset_ParamEQ_FrequencyGain)] public float ParamEQ_FrequencyGain;
        
        // [FieldOffset(Offset_Mask)] public FixedBitArray64 Mask;
        
        // ----------------------------------------------------------------------------------------
        // Offsets
        // ----------------------------------------------------------------------------------------

        // private const int Offset_Pitch = 4 * AudioGameStatic.Index_Pitch;
        
        private const int Offset_Lowpass_MixLevel =   4 * AudioGameStatic.Index_Lowpass_MixLevel;
        private const int Offset_Lowpass_CutoffFreq = 4 * AudioGameStatic.Index_Lowpass_CutoffFreq;
        
        private const int Offset_Highpass_MixLevel =   4 * AudioGameStatic.Index_Highpass_MixLevel;
        private const int Offset_Highpass_CutoffFreq = 4 * AudioGameStatic.Index_Highpass_CutoffFreq;
        
        private const int Offset_Echo_MixLevel =    4 * AudioGameStatic.Index_Echo_MixLevel;
        private const int Offset_Echo_Delay =       4 * AudioGameStatic.Index_Echo_Delay;
        private const int Offset_Echo_Decay =       4 * AudioGameStatic.Index_Echo_Decay;
        private const int Offset_Echo_MaxChannels = 4 * AudioGameStatic.Index_Echo_MaxChannels;
        private const int Offset_Echo_DryMix =      4 * AudioGameStatic.Index_Echo_DryMix;
        private const int Offset_Echo_WetMix =      4 * AudioGameStatic.Index_Echo_WetMix;
        
        private const int Offset_Reverb_MixLevel =     4 * AudioGameStatic.Index_SFXReverb_MixLevel;
        private const int Offset_Reverb_DryLevel =     4 * AudioGameStatic.Index_SFXReverb_DryLevel;
        private const int Offset_Reverb_Room =         4 * AudioGameStatic.Index_SFXReverb_Room;
        private const int Offset_Reverb_RoomHF =       4 * AudioGameStatic.Index_SFXReverb_RoomHF;
        private const int Offset_Reverb_RoomLF =       4 * AudioGameStatic.Index_SFXReverb_RoomLF;
        private const int Offset_Reverb_DecayTime =    4 * AudioGameStatic.Index_SFXReverb_DecayTime;
        private const int Offset_Reverb_DecayHFRatio = 4 * AudioGameStatic.Index_SFXReverb_DecayHFRatio;
        private const int Offset_Reverb_Reflections =  4 * AudioGameStatic.Index_SFXReverb_Reflections;
        private const int Offset_Reverb_ReflectDelay = 4 * AudioGameStatic.Index_SFXReverb_ReflectDelay;
        private const int Offset_Reverb_Reverb =       4 * AudioGameStatic.Index_SFXReverb_Reverb;
        private const int Offset_Reverb_ReverbDelay =  4 * AudioGameStatic.Index_SFXReverb_ReverbDelay;
        private const int Offset_Reverb_Diffusion =    4 * AudioGameStatic.Index_SFXReverb_Diffusion;
        private const int Offset_Reverb_Density =      4 * AudioGameStatic.Index_SFXReverb_Density;
        private const int Offset_Reverb_HFReference =  4 * AudioGameStatic.Index_SFXReverb_HFReference;
        private const int Offset_Reverb_LFReference =  4 * AudioGameStatic.Index_SFXReverb_LFReference;
        
        private const int Offset_Chorus_MixLevel =   4 * AudioGameStatic.Index_Chorus_MixLevel;
        private const int Offset_Chorus_DryMix =     4 * AudioGameStatic.Index_Chorus_DryMix;
        private const int Offset_Chorus_WetMixTap1 = 4 * AudioGameStatic.Index_Chorus_WetMixTap1;
        private const int Offset_Chorus_WetMixTap2 = 4 * AudioGameStatic.Index_Chorus_WetMixTap2;
        private const int Offset_Chorus_WetMixTap3 = 4 * AudioGameStatic.Index_Chorus_WetMixTap3;
        private const int Offset_Chorus_Delay =      4 * AudioGameStatic.Index_Chorus_Delay;
        private const int Offset_Chorus_Rate =       4 * AudioGameStatic.Index_Chorus_Rate;
        private const int Offset_Chorus_Depth =      4 * AudioGameStatic.Index_Chorus_Depth;
        private const int Offset_Chorus_Feedback =   4 * AudioGameStatic.Index_Chorus_Feedback;
        
        private const int Offset_PitchShifter_MixLevel =    4 * AudioGameStatic.Index_PitchShifter_MixLevel;
        private const int Offset_PitchShifter_Pitch =       4 * AudioGameStatic.Index_PitchShifter_Pitch;
        private const int Offset_PitchShifter_FFTSize =     4 * AudioGameStatic.Index_PitchShifter_FFTSize;
        private const int Offset_PitchShifter_Overlap =     4 * AudioGameStatic.Index_PitchShifter_Overlap;
        private const int Offset_PitchShifter_MaxChannels = 4 * AudioGameStatic.Index_PitchShifter_MaxChannels;
        
        private const int Offset_Distortion_MixLevel = 4 * AudioGameStatic.Index_Distortion_MixLevel;
        private const int Offset_Distortion_Level =    4 * AudioGameStatic.Index_Distortion_Level;
        
        private const int Offset_Flange_MixLevel = 4 * AudioGameStatic.Index_Flange_MixLevel;
        private const int Offset_Flange_DryMix =   4 * AudioGameStatic.Index_Flange_DryMix;
        private const int Offset_Flange_WetMix =   4 * AudioGameStatic.Index_Flange_WetMix;
        private const int Offset_Flange_Depth =    4 * AudioGameStatic.Index_Flange_Depth;
        private const int Offset_Flange_Rate =     4 * AudioGameStatic.Index_Flange_Rate;
        
        private const int Offset_Compressor_MixLevel =   4 * AudioGameStatic.Index_Compressor_MixLevel;
        private const int Offset_Compressor_Threshold =  4 * AudioGameStatic.Index_Compressor_Threshold;
        private const int Offset_Compressor_Attack =     4 * AudioGameStatic.Index_Compressor_Attack;
        private const int Offset_Compressor_Release =    4 * AudioGameStatic.Index_Compressor_Release;
        private const int Offset_Compressor_MakeUpGain = 4 * AudioGameStatic.Index_Compressor_MakeUpGain;
        
        private const int Offset_Normalize_MixLevel =     4 * AudioGameStatic.Index_Normalize_MixLevel;
        private const int Offset_Normalize_FadeInTime =   4 * AudioGameStatic.Index_Normalize_FadeInTime;
        private const int Offset_Normalize_LowestVolume = 4 * AudioGameStatic.Index_Normalize_LowestVolume;
        private const int Offset_Normalize_MaximumAmp =   4 * AudioGameStatic.Index_Normalize_MaximumAmp;
        
        private const int Offset_ParamEQ_MixLevel =      4 * AudioGameStatic.Index_ParamEQ_MixLevel;
        private const int Offset_ParamEQ_CenterFreq =    4 * AudioGameStatic.Index_ParamEQ_CenterFreq;
        private const int Offset_ParamEQ_OctaveRange =   4 * AudioGameStatic.Index_ParamEQ_OctaveRange;
        private const int Offset_ParamEQ_FrequencyGain = 4 * AudioGameStatic.Index_ParamEQ_FrequencyGain;
        
        private const int Offset_Mask = 4 * AudioGameStatic.UserPropertyCount;
        
        public const int ByteSize = 4 * AudioGameStatic.UserPropertyCountToAlloc;

        public static readonly int[] Offsets = new int[AudioGameStatic.UserPropertyCount]
        {
            Offset_Lowpass_MixLevel,
            Offset_Lowpass_CutoffFreq,

            Offset_Highpass_MixLevel,
            Offset_Highpass_CutoffFreq,

            Offset_Echo_MixLevel,
            Offset_Echo_Delay,
            Offset_Echo_Decay,
            Offset_Echo_MaxChannels,
            Offset_Echo_DryMix,
            Offset_Echo_WetMix,

            Offset_Reverb_MixLevel,
            Offset_Reverb_DryLevel,
            Offset_Reverb_Room,
            Offset_Reverb_RoomHF,
            Offset_Reverb_RoomLF,
            Offset_Reverb_DecayTime,
            Offset_Reverb_DecayHFRatio,
            Offset_Reverb_Reflections,
            Offset_Reverb_ReflectDelay,
            Offset_Reverb_Reverb,
            Offset_Reverb_ReverbDelay,
            Offset_Reverb_Diffusion,
            Offset_Reverb_Density,
            Offset_Reverb_HFReference,
            Offset_Reverb_LFReference,

            Offset_Chorus_MixLevel,
            Offset_Chorus_DryMix,
            Offset_Chorus_WetMixTap1,
            Offset_Chorus_WetMixTap2,
            Offset_Chorus_WetMixTap3,
            Offset_Chorus_Delay,
            Offset_Chorus_Rate,
            Offset_Chorus_Depth,
            Offset_Chorus_Feedback,

            Offset_PitchShifter_MixLevel,
            Offset_PitchShifter_Pitch,
            Offset_PitchShifter_FFTSize,
            Offset_PitchShifter_Overlap,
            Offset_PitchShifter_MaxChannels,

            Offset_Distortion_MixLevel,
            Offset_Distortion_Level,

            Offset_Flange_MixLevel,
            Offset_Flange_DryMix,
            Offset_Flange_WetMix,
            Offset_Flange_Depth,
            Offset_Flange_Rate,

            Offset_Compressor_MixLevel,
            Offset_Compressor_Threshold,
            Offset_Compressor_Attack,
            Offset_Compressor_Release,
            Offset_Compressor_MakeUpGain,

            Offset_Normalize_MixLevel,
            Offset_Normalize_FadeInTime,
            Offset_Normalize_LowestVolume,
            Offset_Normalize_MaximumAmp,

            Offset_ParamEQ_MixLevel,
            Offset_ParamEQ_CenterFreq,
            Offset_ParamEQ_OctaveRange,
            Offset_ParamEQ_FrequencyGain,
        };
        
        public static unsafe T GetData<T>(ref AudioProperties properties, int propertyIndex) where T : unmanaged
        {
            var offset = Offsets[propertyIndex];
            fixed (AudioProperties* ptr = &properties)
            {
                var offsetPtr = (byte*)ptr + offset; // move pointer to property
                return *(T*)offsetPtr; // reinterpret to pointer on necessary type
            }
        }
    }
}