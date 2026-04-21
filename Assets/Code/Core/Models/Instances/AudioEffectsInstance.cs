using BHSDK.Models.Audio;
using Core.Models.Interfaces;
using Core.Models.Values.Audio;

namespace Core.Models.Instances
{
    public struct AudioEffectsInstance : IInstanceState
    {
        public AudioLowpassState Lowpass;
        public AudioHighpassState Highpass;
        public AudioEchoState Echo;
        public AudioReverbState Reverb;
        public AudioChorusState Chorus;
        public AudioPitchShifterState PitchShifter;
        public AudioDistortionState Distortion;
        public AudioFlangeState Flange;
        public AudioCompressorState Compressor;
        public AudioNormalizeState Normalize;
        public AudioParamEQState ParamEQ;
        
        public AudioEffectsInstance(LevelTrackEffects effects)
        {
            Lowpass = new AudioLowpassState(effects.Lowpass);
            Highpass = new AudioHighpassState(effects.Highpass);
            Echo = new AudioEchoState(effects.Echo);
            Reverb = new AudioReverbState(effects.Reverb);
            Chorus = new AudioChorusState(effects.Chorus);
            PitchShifter = new AudioPitchShifterState(effects.PitchShifter);
            Distortion = new AudioDistortionState(effects.Distortion);
            Flange = new AudioFlangeState(effects.Flange);
            Compressor = new AudioCompressorState(effects.Compressor);
            Normalize = new AudioNormalizeState(effects.Normalize);
            ParamEQ = new AudioParamEQState(effects.ParamEQ);
        }
    }
}