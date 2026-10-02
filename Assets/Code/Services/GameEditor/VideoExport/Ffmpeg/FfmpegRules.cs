namespace BH.Services.GameEditor.VideoExport.Ffmpeg
{
    /// <summary> The fixed numbers of the ffmpeg integration. The public docs name
    /// <see cref="MinMajor"/>.<see cref="MinMinor"/> through <c>ffmpeg.min_version</c> in
    /// <c>DocsPublic/values.yaml</c> - change both or neither. </summary>
    public static class FfmpegRules
    {
        /// <summary> The oldest release accepted. Older is refused, never degraded: every flag
        /// <c>FfmpegArguments</c> writes is checked against it. </summary>
        public const int MinMajor = 7;

        /// <summary> See <see cref="MinMajor"/>. </summary>
        public const int MinMinor = 0;

        /// <summary> How long a probe (<c>-version</c>, <c>-encoders</c>) may run before it is killed. </summary>
        public const int ProbeTimeoutMs = 5000;

        /// <summary> How many lines of ffmpeg's stderr a failure reports. </summary>
        public const int ErrorTailLines = 20;

        /// <summary> The environment variable naming an ffmpeg executable. </summary>
        public const string PathVariable = "BH_FFMPEG";
    }
}
