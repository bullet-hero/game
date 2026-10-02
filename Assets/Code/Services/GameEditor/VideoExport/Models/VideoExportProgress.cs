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

        /// <summary> Every frame is rendered and the sound is still being recorded in real time;
        /// <c>Sound</c> is how far. </summary>
        RecordingSound = 9,
    }

    /// <summary> One progress report of a running export. </summary>
    public readonly struct VideoExportProgress
    {
        /// <summary> <see cref="Sound"/> of an export that records no sound in real time. </summary>
        public const float NoSound = -1f;

        public VideoExportProgress(VideoExportStage stage, int frame, int frameCount, double elapsedSeconds,
            string errorText = null, float sound = NoSound)
        {
            Stage = stage;
            Frame = frame;
            FrameCount = frameCount;
            ElapsedSeconds = elapsedSeconds;
            ErrorText = errorText;
            Sound = sound;
        }

        public VideoExportStage Stage { get; }

        /// <summary> Output frames captured so far. </summary>
        public int Frame { get; }

        public int FrameCount { get; }
        public double ElapsedSeconds { get; }

        /// <summary> Why it failed; null otherwise. </summary>
        public string ErrorText { get; }

        /// <summary> The second timeline: how far the real-time sound recording is, 0 to 1, or
        /// <see cref="NoSound"/> when the export records none (no effects, offline mix, sound only).
        /// 0 also while it waits for the frames to finish, when it is recorded after them. </summary>
        public float Sound { get; }

        public bool HasSound => Sound >= 0f;

        /// <summary> Whether the export has ended, whichever way. </summary>
        public bool IsFinal => Stage is VideoExportStage.Done or VideoExportStage.Failed or VideoExportStage.Cancelled;
    }
}
