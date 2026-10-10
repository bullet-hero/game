namespace BH.GamePlayer.Models.PostProcessing
{
    // The one frame data that carries an ADDRESS, not values: ColorCurves resolves to AnimationCurves no job
    // may touch, so the job answers which two keyframes bracket the playhead and t; PostProcessingProvider
    // resolves them. No Lerp: curves blend per SAMPLE (ApplyColorCurves).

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
