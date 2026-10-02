namespace BH.Services.GameEditor.VideoExport.Models
{
    /// <summary> Where a running export is. </summary>
    public enum VideoExportStage : byte
    {
        Preparing = 0,
        Preroll = 1,
        Rendering = 2,
        Encoding = 3,
        Muxing = 4,
        Done = 5,
        Failed = 6,
        Cancelled = 7,

        /// <summary> The warm bot works its route out before the first frame; <c>Frame</c> of
        /// <c>FrameCount</c> is how far. </summary>
        Baking = 8,

        /// <summary> The level plays once more in real time while its sound is recorded; <c>Frame</c>
        /// of <c>FrameCount</c> is how far. </summary>
        RecordingSound = 9,
    }

    /// <summary> One progress report of a running export. </summary>
    public readonly struct VideoExportProgress
    {
        public VideoExportProgress(VideoExportStage stage, int frame, int frameCount, double elapsedSeconds,
            string errorText = null)
        {
            Stage = stage;
            Frame = frame;
            FrameCount = frameCount;
            ElapsedSeconds = elapsedSeconds;
            ErrorText = errorText;
        }

        public VideoExportStage Stage { get; }

        /// <summary> Output frames captured so far. </summary>
        public int Frame { get; }

        public int FrameCount { get; }
        public double ElapsedSeconds { get; }

        /// <summary> Why it failed; null otherwise. </summary>
        public string ErrorText { get; }

        /// <summary> Whether the export has ended, whichever way. </summary>
        public bool IsFinal => Stage is VideoExportStage.Done or VideoExportStage.Failed or VideoExportStage.Cancelled;
    }
}
