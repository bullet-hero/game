using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using BH.Services.GameEditor.VideoExport.Models;

namespace BH.Services.GameEditor.VideoExport.Ffmpeg
{
    // EVERY FRAME ARRIVES AS RAW RGBA, BOTTOM-UP, on stdin: a GPU readback's first row is the
    // image's bottom one, hence the `vflip` at the head of every filter chain.
    //
    // THE COLOUR PATH IS PASS-THROUGH (Gamma project, see Docs/Issues/COLOR_SPACE_HISTORY.md): the
    // bytes are the authored colours already, so the one conversion that happens - RGB to YUV - is
    // pinned to BT.709 in the filter AND tagged on the stream. Untagged, a player guesses BT.601 for
    // anything at or below 576 lines and every red shifts.
    //
    // A FORMAT IS A CONTAINER PLUS A CODEC, and the window offers them as two choices. Underneath it
    // stays one flat table of definitions with stable ids - the id is what local.json remembers, and
    // the first seven are the ids the first build wrote. Four kinds, and each takes a different path:
    //   Video     - pass 1 pipes the frames into a video-only temp file, pass 2 muxes it with the WAV
    //               and copies the video untouched (no WAV: the temp file is moved into place);
    //   Animated  - GIF, animated WebP, APNG: no sound. WebP and APNG encode straight from the pipe;
    //               GIF goes through a lossless temp file and a palette, because one global palette
    //               computed over the whole clip is what keeps a GIF from shimmering, and computing it
    //               in the same pass would buffer every raw frame in memory;
    //   Sequence  - numbered images in a folder, the WAV copied beside them as audio.wav;
    //   AudioOnly - nothing is rendered at all: the WAV is converted into the chosen audio format.
    //
    // QUALITY PER ENCODER FAMILY, not per preset - an x264 CRF means nothing to NVENC. Two places the
    // plan's table was corrected while writing this, both recorded in the plan: NVENC's `-cq 0` means
    // "automatic", not lossless, so Lossless there is `-tune lossless`; and SVT-AV1 has no lossless
    // mode at all, so its Lossless is High.

    /// <summary> ffmpeg command lines for an export: the format table, encoder choice, and every
    /// pass. Pure - nothing here runs a process. </summary>
    public static class FfmpegArguments
    {
        /// <summary> One output format before this machine's encoders are known. </summary>
        public sealed class Definition
        {
            public Definition(string id, VideoPresetKind kind, string container, string codec, string extension,
                string[] encoders, string[] audio = null, string audioKey = null, bool fullRange = false,
                bool fastStart = false, bool hvcTag = false, bool supportsQuality = true)
            {
                Id = id;
                Kind = kind;
                Container = container;
                Codec = codec;
                Extension = extension;
                Encoders = encoders;
                Audio = audio;
                AudioKey = audioKey ?? (kind == VideoPresetKind.Sequence ? AudioBesideKey : NoAudioKey);
                FullRange = fullRange;
                FastStart = fastStart;
                HvcTag = hvcTag;
                SupportsQuality = supportsQuality;
            }

            public string Id { get; }
            public VideoPresetKind Kind { get; }

            /// <summary> The first choice in the window; its name is <c>editor_video-export_container_&lt;id&gt;</c>. </summary>
            public string Container { get; }

            /// <summary> The second choice; its name is <c>editor_video-export_codec_&lt;id&gt;</c>. </summary>
            public string Codec { get; }

            /// <summary> The output file's extension without the dot; for a sequence, each frame's. </summary>
            public string Extension { get; }

            /// <summary> Encoders in order of preference - hardware first. </summary>
            public IReadOnlyList<string> Encoders { get; }

            /// <summary> The audio flags of the mux pass (Video) or the only pass (AudioOnly). </summary>
            public IReadOnlyList<string> Audio { get; }

            /// <summary> What the window says about the sound this format carries. </summary>
            public string AudioKey { get; }

            /// <summary> PC (full) range instead of TV, which is what editors expect of ProRes and FFV1. </summary>
            public bool FullRange { get; }

            public bool FastStart { get; }
            public bool HvcTag { get; }
            public bool SupportsQuality { get; }
        }

        public const string SequencePresetId = "png_sequence";
        public const string SequenceAudioFileName = "audio.wav";

        private const string AacKey = "editor_video-export_audio-codec_aac";
        private const string FlacKey = "editor_video-export_audio-codec_flac";
        private const string PcmKey = "editor_video-export_audio-codec_pcm";
        private const string OpusKey = "editor_video-export_audio-codec_opus";
        private const string Mp3Key = "editor_video-export_audio-codec_mp3";
        private const string NoAudioKey = "editor_video-export_audio-codec_none";
        private const string AudioBesideKey = "editor_video-export_audio-codec_wav-beside";

        private static readonly string[] H264 =
            { "h264_nvenc", "h264_amf", "h264_qsv", "h264_videotoolbox", "libx264", "h264_mf", "libopenh264" };

        private static readonly string[] Hevc =
            { "hevc_nvenc", "hevc_amf", "hevc_qsv", "hevc_videotoolbox", "libx265" };

        private static readonly string[] Av1 = { "av1_nvenc", "av1_amf", "av1_qsv", "libsvtav1", "libaom-av1" };
        private static readonly string[] Vp9 = { "libvpx-vp9" };
        private static readonly string[] ProRes = { "prores_ks", "prores_videotoolbox" };

        private static readonly string[] Aac = { "-c:a", "aac", "-b:a", "320k" };
        private static readonly string[] Flac = { "-c:a", "flac" };
        private static readonly string[] Pcm = { "-c:a", "pcm_s16le" };
        private static readonly string[] Opus = { "-c:a", "libopus", "-b:a", "256k" };
        private static readonly string[] Mp3 = { "-c:a", "libmp3lame", "-b:a", "320k" };

        private const VideoPresetKind V = VideoPresetKind.Video;
        private const VideoPresetKind A = VideoPresetKind.Animated;
        private const VideoPresetKind S = VideoPresetKind.Sequence;
        private const VideoPresetKind O = VideoPresetKind.AudioOnly;

        /// <summary> Every format, in the order the window lists containers and codecs. </summary>
        public static readonly IReadOnlyList<Definition> Definitions = new[]
        {
            new Definition("h264_mp4", V, "mp4", "h264", "mp4", H264, Aac, AacKey, fastStart: true),
            new Definition("hevc_mp4", V, "mp4", "hevc", "mp4", Hevc, Aac, AacKey, fastStart: true, hvcTag: true),
            new Definition("av1_mp4", V, "mp4", "av1", "mp4", Av1, Aac, AacKey, fastStart: true),

            new Definition("h264_mkv", V, "mkv", "h264", "mkv", H264, Flac, FlacKey),
            new Definition("hevc_mkv", V, "mkv", "hevc", "mkv", Hevc, Flac, FlacKey),
            new Definition("av1_mkv", V, "mkv", "av1", "mkv", Av1, Flac, FlacKey),
            new Definition("vp9_mkv", V, "mkv", "vp9", "mkv", Vp9, Flac, FlacKey),
            new Definition("ffv1_mkv", V, "mkv", "ffv1", "mkv", new[] { "ffv1" }, Flac, FlacKey, fullRange: true,
                supportsQuality: false),

            new Definition("h264_mov", V, "mov", "h264", "mov", H264, Pcm, PcmKey, fastStart: true),
            new Definition("hevc_mov", V, "mov", "hevc", "mov", Hevc, Pcm, PcmKey, fastStart: true, hvcTag: true),
            new Definition("prores_mov", V, "mov", "prores", "mov", ProRes, Pcm, PcmKey, fullRange: true,
                fastStart: true),

            new Definition("vp9_webm", V, "webm", "vp9", "webm", Vp9, Opus, OpusKey),
            new Definition("av1_webm", V, "webm", "av1", "webm", Av1, Opus, OpusKey),

            new Definition("gif", A, "gif", "gif", "gif", new[] { "gif" }, supportsQuality: false),
            new Definition("webp_anim", A, "webp", "webp", "webp", new[] { "libwebp_anim" }),
            new Definition("apng", A, "apng", "apng", "png", new[] { "apng" }, supportsQuality: false),

            new Definition(SequencePresetId, S, "sequence", "png", "png", new[] { "png" }, supportsQuality: false),
            new Definition("jpeg_sequence", S, "sequence", "jpeg", "jpg", new[] { "mjpeg" }),
            new Definition("webp_sequence", S, "sequence", "webp", "webp", new[] { "libwebp" }),
            new Definition("tiff_sequence", S, "sequence", "tiff", "tif", new[] { "tiff" }, supportsQuality: false),

            new Definition("wav_audio", O, "audio", "wav", "wav", new[] { "pcm_s16le" }, Pcm, PcmKey,
                supportsQuality: false),
            new Definition("flac_audio", O, "audio", "flac", "flac", new[] { "flac" }, Flac, FlacKey,
                supportsQuality: false),
            new Definition("mp3_audio", O, "audio", "mp3", "mp3", new[] { "libmp3lame" }, Mp3, Mp3Key,
                supportsQuality: false),
            new Definition("opus_audio", O, "audio", "opus", "opus", new[] { "libopus" }, Opus, OpusKey,
                supportsQuality: false),
        };

        /// <summary> The formats this machine can produce, each with the first of its encoders that
        /// <paramref name="encoders"/> holds. Pass only encoders known to WORK, not merely listed. A
        /// format with sound also needs its audio encoder. </summary>
        public static List<VideoPreset> Resolve(ICollection<string> encoders)
        {
            var presets = new List<VideoPreset>();
            foreach (var definition in Definitions)
            {
                if (definition.Audio != null && !encoders.Contains(AudioEncoderOf(definition))) continue;

                foreach (var encoder in definition.Encoders)
                {
                    if (!encoders.Contains(encoder)) continue;
                    presets.Add(ToPreset(definition, encoder));
                    break;
                }
            }

            return presets;
        }

        /// <summary> The definition behind a preset id, or null. </summary>
        public static Definition Find(string presetId)
        {
            foreach (var definition in Definitions)
                if (definition.Id == presetId)
                    return definition;
            return null;
        }

        /// <summary> A preset as it would resolve with <paramref name="encoder"/>. </summary>
        public static VideoPreset ToPreset(Definition definition, string encoder) =>
            new(definition.Id, definition.Kind, definition.Container, definition.Codec, definition.Extension,
                encoder, definition.Kind == VideoPresetKind.Video && SupportsFullChroma(encoder),
                definition.SupportsQuality, definition.AudioKey);

        /// <summary> Pass 1: raw frames on stdin into <paramref name="outputPath"/> - the temp video
        /// (Video, GIF), the final file (animated WebP, APNG), or the sequence folder. </summary>
        public static List<string> BuildVideoPass(in VideoExportJob job, string outputPath)
        {
            var settings = job.Settings;
            var preset = job.Preset;
            var definition = Find(preset.Id) ?? throw new ArgumentException("Unknown preset " + preset.Id);
            if (definition.Kind == VideoPresetKind.AudioOnly)
                throw new InvalidOperationException(preset.Id + " renders no frames.");

            var args = new List<string>
            {
                "-hide_banner", "-loglevel", "error", "-y",
                "-f", "rawvideo", "-pix_fmt", "rgba",
                "-s", settings.Width.ToString(CultureInfo.InvariantCulture) + "x" +
                      settings.Height.ToString(CultureInfo.InvariantCulture),
                "-framerate", settings.Fps.ToString(CultureInfo.InvariantCulture),
                "-i", "pipe:0",
            };

            switch (definition.Kind)
            {
                case VideoPresetKind.Sequence:
                    args.AddRange(new[] { "-vf", "vflip", "-c:v", preset.Encoder });
                    args.AddRange(ImageArgs(preset.Encoder, settings.Quality));
                    args.AddRange(new[] { "-start_number", "1", "-f", "image2" });
                    args.Add(Path.Combine(outputPath, SequencePattern(job.FrameCount, definition.Extension)));
                    return args;

                case VideoPresetKind.Animated when preset.Encoder == "gif":
                    // Lossless and RGB into the temp file; the palette passes make the GIF.
                    args.AddRange(new[] { "-vf", "vflip", "-c:v", "ffv1", "-pix_fmt", "bgr0", "-an", outputPath });
                    return args;

                case VideoPresetKind.Animated:
                    args.AddRange(new[] { "-vf", "vflip", "-c:v", preset.Encoder });
                    args.AddRange(ImageArgs(preset.Encoder, settings.Quality));
                    args.AddRange(preset.Encoder == "apng"
                        ? new[] { "-plays", "0", "-f", "apng" }
                        : new[] { "-loop", "0" });
                    args.Add("-an");
                    args.Add(outputPath);
                    return args;
            }

            var range = definition.FullRange ? "pc" : "tv";
            var pixelFormat = PixelFormat(preset.Encoder, settings.FullChroma && preset.SupportsFullChroma);
            args.Add("-vf");
            args.Add($"vflip,scale=out_color_matrix=bt709:out_range={range},format={pixelFormat}");
            args.AddRange(new[]
            {
                "-colorspace", "bt709", "-color_primaries", "bt709", "-color_trc", "bt709", "-color_range", range,
            });
            args.AddRange(new[] { "-c:v", preset.Encoder });
            args.AddRange(QualityArgs(preset.Encoder, settings.Quality,
                settings.FullChroma && preset.SupportsFullChroma));
            if (definition.HvcTag) args.AddRange(new[] { "-tag:v", "hvc1" });
            args.Add("-an");
            args.Add(outputPath);
            return args;
        }

        /// <summary> Pass 2: the temp video and the WAV into the final file; the video is copied. </summary>
        public static List<string> BuildMuxPass(string tempVideoPath, string wavPath, in VideoExportJob job)
        {
            var definition = Find(job.Preset.Id) ?? throw new ArgumentException("Unknown preset " + job.Preset.Id);
            if (definition.Kind != VideoPresetKind.Video || definition.Audio == null)
                throw new InvalidOperationException(job.Preset.Id + " has no mux pass.");

            var args = new List<string>
            {
                "-hide_banner", "-loglevel", "error", "-y",
                "-i", tempVideoPath, "-i", wavPath,
                "-map", "0:v:0", "-map", "1:a:0",
                "-c:v", "copy",
            };
            args.AddRange(definition.Audio);
            args.Add("-shortest");
            if (definition.HvcTag) args.AddRange(new[] { "-tag:v", "hvc1" });
            if (definition.FastStart) args.AddRange(new[] { "-movflags", "+faststart" });
            args.Add(job.OutputPath);
            return args;
        }

        /// <summary> The only pass of a sound-only export: the WAV into the chosen audio format. </summary>
        public static List<string> BuildAudioPass(string wavPath, in VideoExportJob job)
        {
            var definition = Find(job.Preset.Id) ?? throw new ArgumentException("Unknown preset " + job.Preset.Id);
            if (definition.Kind != VideoPresetKind.AudioOnly)
                throw new InvalidOperationException(job.Preset.Id + " is not a sound-only format.");

            var args = new List<string> { "-hide_banner", "-loglevel", "error", "-y", "-i", wavPath, "-vn" };
            args.AddRange(definition.Audio);
            args.Add(job.OutputPath);
            return args;
        }

        /// <summary> GIF, second pass: one palette for the whole clip, from the lossless temp file. </summary>
        public static List<string> BuildPalettePass(string tempVideoPath, string palettePath) => new()
        {
            "-hide_banner", "-loglevel", "error", "-y",
            "-i", tempVideoPath, "-vf", "palettegen=stats_mode=diff", palettePath,
        };

        /// <summary> GIF, third pass: the temp file mapped onto the palette, looping forever. </summary>
        public static List<string> BuildPaletteUsePass(string tempVideoPath, string palettePath, string outputPath) =>
            new()
            {
                "-hide_banner", "-loglevel", "error", "-y",
                "-i", tempVideoPath, "-i", palettePath,
                "-lavfi", "[0:v][1:v]paletteuse=dither=bayer:bayer_scale=5:diff_mode=rectangle",
                "-loop", "0", outputPath,
            };

        /// <summary> The audio encoder a format with sound needs, from its audio flags. </summary>
        public static string AudioEncoderOf(Definition definition)
        {
            if (definition.Audio == null) return null;
            for (var i = 0; i + 1 < definition.Audio.Count; i++)
                if (definition.Audio[i] == "-c:a")
                    return definition.Audio[i + 1];
            return null;
        }

        /// <summary> Whether <paramref name="encoder"/> runs on a GPU or a media engine - listed by a
        /// build whether or not this machine has one, so it is test-encoded before it is trusted. </summary>
        public static bool IsHardware(string encoder) =>
            encoder.EndsWith("_nvenc", StringComparison.Ordinal) ||
            encoder.EndsWith("_amf", StringComparison.Ordinal) ||
            encoder.EndsWith("_qsv", StringComparison.Ordinal) ||
            encoder.EndsWith("_videotoolbox", StringComparison.Ordinal) ||
            encoder.EndsWith("_mf", StringComparison.Ordinal);

        /// <summary> A tenth of a second of black through <paramref name="encoder"/> into nothing, in
        /// the pixel format an export would hand it. Exit 0 means the encoder works here. </summary>
        public static List<string> BuildEncoderTest(string encoder) => new()
        {
            "-hide_banner", "-loglevel", "error", "-y",
            "-f", "lavfi", "-i", "color=black:s=256x256:d=0.1",
            "-vf", "format=" + PixelFormat(encoder, false),
            "-c:v", encoder, "-f", "null", "-",
        };

        /// <summary> <c>frame_%06d.png</c>, wider only past a million frames. </summary>
        public static string SequencePattern(int frameCount, string extension = "png")
        {
            var digits = Math.Max(6, frameCount.ToString(CultureInfo.InvariantCulture).Length);
            return "frame_%0" + digits.ToString(CultureInfo.InvariantCulture) + "d." + extension;
        }

        #region Encoder families

        private static bool IsNvenc(string encoder) => encoder.EndsWith("_nvenc", StringComparison.Ordinal);

        private static bool IsBitrateOnly(string encoder) =>
            encoder.EndsWith("_amf", StringComparison.Ordinal) || encoder.EndsWith("_qsv", StringComparison.Ordinal) ||
            encoder.EndsWith("_videotoolbox", StringComparison.Ordinal) || encoder == "h264_mf" ||
            encoder == "libopenh264";

        private static bool SupportsFullChroma(string encoder) =>
            encoder is "libx264" or "libx265" or "h264_nvenc" or "hevc_nvenc" or "libvpx-vp9" or "prores_ks"
                or "prores_videotoolbox";

        private static string PixelFormat(string encoder, bool fullChroma)
        {
            switch (encoder)
            {
                case "prores_ks":
                case "prores_videotoolbox":
                    return fullChroma ? "yuv444p10le" : "yuv422p10le";
                case "ffv1":
                    return "yuv444p";
            }

            if (fullChroma) return "yuv444p";

            // The hardware encoders behind AMF, QSV, VideoToolbox and Media Foundation take NV12
            // natively; handing them planar 4:2:0 makes ffmpeg fail the negotiation instead.
            return IsBitrateOnly(encoder) && encoder != "libopenh264" ? "nv12" : "yuv420p";
        }

        // Images and animations: the encoder's own pixel format and quality scale. JPEG is the one
        // without alpha, and its full-range "j" format keeps the colours the bytes already are.
        private static IEnumerable<string> ImageArgs(string encoder, VideoQuality quality)
        {
            var q = (int)quality;
            switch (encoder)
            {
                case "mjpeg":
                    return new[] { "-pix_fmt", "yuvj444p", "-q:v", new[] { "8", "5", "2", "1" }[q] };
                case "libwebp":
                case "libwebp_anim":
                    return quality == VideoQuality.Lossless
                        ? new[] { "-pix_fmt", "bgra", "-lossless", "1" }
                        : new[] { "-pix_fmt", "yuva420p", "-quality", new[] { "50", "75", "90" }[q] };
                case "apng":
                case "png":
                case "tiff":
                    return new[] { "-pix_fmt", "rgba" };
                default:
                    return Array.Empty<string>();
            }
        }

        private static readonly string[] Bitrates = { "8M", "16M", "40M", "100M" };

        private static IEnumerable<string> QualityArgs(string encoder, VideoQuality quality, bool fullChroma)
        {
            var q = (int)quality;
            var lossless = quality == VideoQuality.Lossless;

            // AV1 ON NVENC IS ITS OWN CASE, measured 2026-10-03 on ffmpeg 8.0: `-rc vbr -cq N -b:v 0`
            // produced a stream the libaom decoder rejects frame by frame ("No sequence header") in
            // every container, and `-tune lossless` is refused by the GPU outright. Constant QP decodes
            // cleanly; Lossless is High, as on SVT-AV1.
            if (encoder == "av1_nvenc")
            {
                var i = Math.Min(q, (int)VideoQuality.High);
                return new[]
                {
                    "-rc", "constqp", "-qp", new[] { "36", "28", "20" }[i], "-preset", new[] { "p4", "p5", "p7" }[i],
                };
            }

            if (IsNvenc(encoder))
            {
                if (lossless) return new[] { "-tune", "lossless", "-preset", "p7" };
                var cq = new[] { "32", "26", "19" }[q];
                var preset = new[] { "p4", "p5", "p7" }[q];
                return new[] { "-rc", "vbr", "-cq", cq, "-b:v", "0", "-preset", preset };
            }

            // ProRes is profile-driven on either encoder, VideoToolbox's included.
            if (encoder is "prores_ks" or "prores_videotoolbox")
                return new[] { "-profile:v", fullChroma ? "4" : new[] { "0", "2", "3", "3" }[q] };

            if (IsBitrateOnly(encoder)) return new[] { "-b:v", Bitrates[q] };

            switch (encoder)
            {
                case "libx264":
                    return new[]
                    {
                        "-crf", new[] { "28", "22", "16", "0" }[q],
                        "-preset", new[] { "veryfast", "medium", "slow", "slow" }[q],
                    };
                case "libx265":
                    return lossless
                        ? new[] { "-x265-params", "lossless=1" }
                        : new[] { "-crf", new[] { "30", "24", "18" }[q] };
                case "libvpx-vp9":
                    return lossless
                        ? new[] { "-lossless", "1", "-row-mt", "1" }
                        : new[] { "-crf", new[] { "40", "32", "24" }[q], "-b:v", "0", "-row-mt", "1" };
                case "libsvtav1":
                {
                    var i = Math.Min(q, (int)VideoQuality.High);
                    return new[] { "-crf", new[] { "40", "32", "24" }[i], "-preset", new[] { "10", "8", "6" }[i] };
                }
                case "libaom-av1":
                    return new[]
                        { "-crf", new[] { "40", "32", "24", "0" }[q], "-b:v", "0", "-cpu-used", "6", "-row-mt", "1" };
                case "ffv1":
                    return new[] { "-level", "3" };
                default:
                    return Array.Empty<string>();
            }
        }

        #endregion
    }
}