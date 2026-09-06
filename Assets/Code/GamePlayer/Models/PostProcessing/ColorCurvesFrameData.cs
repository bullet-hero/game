namespace BH.GamePlayer.Models.PostProcessing
{
    // THE ONE FRAME DATA THAT CARRIES AN ADDRESS RATHER THAN VALUES. Every other post-processing
    // effect resolves to numbers a job can lerp; a ColorCurves key resolves to eight AnimationCurves,
    // which no job may touch. So the job answers the part it can - WHICH two keyframes bracket the
    // playhead and how far between them it sits - and PostProcessingProvider does the resolving on
    // the main thread out of LevelState's ColorCurvesGroup, keyed by those same two frames.
    //
    // There is no Lerp here for the same reason: two curves are blended per SAMPLE, not per field,
    // and that blend is the provider's own (see ApplyColorCurves).

    /// <summary> Which ColorCurves keyframes this frame sits between, and how far. </summary>
    public struct ColorCurvesFrameData
    {
        /// <summary> The keyframe at or before the playhead - the frame its curves are keyed by. </summary>
        public int StartFrame;

        /// <summary> The keyframe after it, or StartFrame itself when there is nothing to blend
        /// toward (before the first key, after the last, or on an exact hit). </summary>
        public int EndFrame;

        /// <summary> How far between the two, eased already. Meaningless when the two are equal. </summary>
        public float T;

        public bool Active;
    }
}
