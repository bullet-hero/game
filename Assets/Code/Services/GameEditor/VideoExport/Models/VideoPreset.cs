namespace BH.Services.GameEditor.VideoExport.Models
{
    /// <summary> Which path an export takes; see <c>FfmpegArguments</c>' header. </summary>
    public enum VideoPresetKind : byte
    {
        Video = 0,
        Animated = 1,
        Sequence = 2,
        AudioOnly = 3,
    }

    /// <summary> One output format as THIS machine's ffmpeg can produce it: a format definition with
    /// its encoder already chosen (<c>FfmpegArguments.Resolve</c>). </summary>
    public readonly struct VideoPreset
    {
        public VideoPreset(string id, VideoPresetKind kind, string container, string codec, string extension,
            string encoder, bool supportsFullChroma, bool supportsQuality, string audioKey)
        {
            Id = id;
            Kind = kind;
            Container = container;
            Codec = codec;
            Extension = extension;
            Encoder = encoder;
            SupportsFullChroma = supportsFullChroma;
            SupportsQuality = supportsQuality;
            AudioKey = audioKey;
        }

        /// <summary> Stable id, persisted as <see cref="VideoExportSettings.PresetId"/>. </summary>
        public string Id { get; }

        public VideoPresetKind Kind { get; }

        /// <summary> The container choice: <c>mp4</c>, <c>mkv</c>, <c>gif</c>, <c>sequence</c>, <c>audio</c>... </summary>
        public string Container { get; }

        /// <summary> The codec choice inside the container. </summary>
        public string Codec { get; }

        /// <summary> The output file's extension without the dot; for a sequence, each frame's. </summary>
        public string Extension { get; }

        /// <summary> A numbered image sequence in a folder instead of one file. </summary>
        public bool IsSequence => Kind == VideoPresetKind.Sequence;

        /// <summary> Nothing is rendered: the level's sound alone. </summary>
        public bool IsAudioOnly => Kind == VideoPresetKind.AudioOnly;

        /// <summary> Whether the output can carry the level's sound at all. </summary>
        public bool CarriesAudio => Kind != VideoPresetKind.Animated;

        /// <summary> What the window says about this format's sound. </summary>
        public string AudioKey { get; }

        /// <summary> The ffmpeg encoder name this machine will use. </summary>
        public string Encoder { get; }

        /// <summary> Whether 4:4:4 (or 4444) is available with <see cref="Encoder"/>. </summary>
        public bool SupportsFullChroma { get; }

        /// <summary> False for formats that are lossless by nature; the window hides Quality. </summary>
        public bool SupportsQuality { get; }

        public bool IsValid => !string.IsNullOrEmpty(Id);
    }

    /// <summary> One export as the encoder sees it. </summary>
    public readonly struct VideoExportJob
    {
        public VideoExportJob(VideoExportSettings settings, VideoPreset preset, string outputPath, string tempFolder,
            int frameCount)
        {
            Settings = settings;
            Preset = preset;
            OutputPath = outputPath;
            TempFolder = tempFolder;
            FrameCount = frameCount;
        }

        public VideoExportSettings Settings { get; }
        public VideoPreset Preset { get; }

        /// <summary> A file for a video, a folder for a sequence. </summary>
        public string OutputPath { get; }

        /// <summary> This job's own folder under <c>recordings/&lt;level id&gt;/.tmp/</c>. </summary>
        public string TempFolder { get; }

        public int FrameCount { get; }
    }
}
