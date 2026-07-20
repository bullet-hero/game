namespace BH.GamePlayer.Models.PostProcessing
{
    /// <summary> Aggregate of every resolved PostProcessing effect for the current frame - one instance
    /// lives in LevelFrameState.FramePostProcessing, written by BuildPostProcessingJob, read by
    /// PostProcessingProvider.Apply. Default (all-zero) fields mean "off" for every effect (0 intensity/weight). </summary>
    public struct PostProcessingFrameState
    {
        /// <summary> Level-wide on/off switch (PostProcessingGroup.Active) - drives PostProcessingProvider's
        /// Volume.weight, separate from each effect's own per-keyframe Active. </summary>
        public bool Active;

        public BloomFrameData Bloom;
        public ChromaticAberrationFrameData ChromaticAberration;
        public VignetteFrameData Vignette;
        public LensDistortionFrameData LensDistortion;
        public FilmGrainFrameData FilmGrain;
        public MotionBlurFrameData MotionBlur;
        public ColorCurvesFrameData ColorCurves;
        public LiftGammaGainFrameData LiftGammaGain;
        public ShadowsMidtonesHighlightsFrameData ShadowsMidtonesHighlights;
        public WhiteBalanceFrameData WhiteBalance;
        public AnalogGlitchFrameData AnalogGlitch;
        public DigitalGlitchFrameData DigitalGlitch;

        public static readonly PostProcessingFrameState Default = new();
    }
}
