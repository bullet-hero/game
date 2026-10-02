using System.Collections.Generic;
using System.Linq;
using BH.Services.GameEditor.VideoExport.Ffmpeg;
using BH.Services.GameEditor.VideoExport.Models;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    // What is pinned here is what a wrong value would silently cost: the colour tags (shifted reds in
    // every player), the vflip (an upside-down video), the encoder choice order (a software encode
    // where hardware was there) and the quality mapping per encoder family.

    /// <summary> FfmpegArguments: preset resolution and both passes' command lines. </summary>
    public class FfmpegArgumentsTests
    {
        private static VideoExportJob Job(string presetId, string encoder, VideoQuality quality = VideoQuality.High,
            bool fullChroma = false)
        {
            var settings = VideoExportSettings.Default;
            settings.PresetId = presetId;
            settings.Quality = quality;
            settings.FullChroma = fullChroma;
            var preset = FfmpegArguments.ToPreset(FfmpegArguments.Find(presetId), encoder);
            return new VideoExportJob(settings, preset, "out/final." + preset.Extension, "tmp", 120);
        }

        private static string ValueAfter(IList<string> args, string flag)
        {
            var i = args.IndexOf(flag);
            return i < 0 || i + 1 >= args.Count ? null : args[i + 1];
        }

        [TestCase("h264_mp4", "libx264", "yuv420p", "tv")]
        [TestCase("h264_mp4", "h264_nvenc", "yuv420p", "tv")]
        [TestCase("h264_mp4", "h264_qsv", "nv12", "tv")]
        [TestCase("hevc_mp4", "libx265", "yuv420p", "tv")]
        [TestCase("prores_mov", "prores_ks", "yuv422p10le", "pc")]
        [TestCase("vp9_webm", "libvpx-vp9", "yuv420p", "tv")]
        [TestCase("av1_mp4", "libsvtav1", "yuv420p", "tv")]
        [TestCase("ffv1_mkv", "ffv1", "yuv444p", "pc")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void VideoPass_CarriesEncoderFlipFormatAndColourTags(string presetId, string encoder, string pixelFormat,
            string range)
        {
            var args = FfmpegArguments.BuildVideoPass(Job(presetId, encoder), "tmp/video");

            Assert.AreEqual("pipe:0", ValueAfter(args, "-i"));
            Assert.AreEqual("rgba", ValueAfter(args, "-pix_fmt"));
            Assert.AreEqual("1920x1080", ValueAfter(args, "-s"));
            Assert.AreEqual("60", ValueAfter(args, "-framerate"));
            Assert.AreEqual(encoder, ValueAfter(args, "-c:v"));
            Assert.AreEqual($"vflip,scale=out_color_matrix=bt709:out_range={range},format={pixelFormat}",
                ValueAfter(args, "-vf"));
            Assert.AreEqual("bt709", ValueAfter(args, "-colorspace"));
            Assert.AreEqual("bt709", ValueAfter(args, "-color_primaries"));
            Assert.AreEqual("bt709", ValueAfter(args, "-color_trc"));
            Assert.AreEqual(range, ValueAfter(args, "-color_range"));
            Assert.Contains("-an", args);
            Assert.AreEqual("tmp/video", args[args.Count - 1]);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void VideoPass_Sequence_IsFlippedRgbaPngWithNoColourConversion()
        {
            var args = FfmpegArguments.BuildVideoPass(Job(FfmpegArguments.SequencePresetId, "png"), "out/seq");

            Assert.AreEqual("vflip", ValueAfter(args, "-vf"));
            Assert.AreEqual("png", ValueAfter(args, "-c:v"));
            Assert.AreEqual("image2", args[args.LastIndexOf("-f") + 1]);
            Assert.AreEqual("1", ValueAfter(args, "-start_number"));
            Assert.IsFalse(args.Contains("-colorspace"));
            StringAssert.EndsWith("frame_%06d.png", args[args.Count - 1]);
            Assert.AreEqual(2, args.Count(a => a == "rgba"), "input and output pixel format are both rgba");
        }

        [TestCase(VideoQuality.Draft, "28", "veryfast")]
        [TestCase(VideoQuality.Standard, "22", "medium")]
        [TestCase(VideoQuality.High, "16", "slow")]
        [TestCase(VideoQuality.Lossless, "0", "slow")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Quality_X264_MapsCrfAndPreset(VideoQuality quality, string crf, string preset)
        {
            var args = FfmpegArguments.BuildVideoPass(Job("h264_mp4", "libx264", quality), "v.mp4");

            Assert.AreEqual(crf, ValueAfter(args, "-crf"));
            Assert.AreEqual(preset, ValueAfter(args, "-preset"));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Quality_NvencLossless_IsTuneLosslessNotCqZero()
        {
            var lossless =
                FfmpegArguments.BuildVideoPass(Job("h264_mp4", "h264_nvenc", VideoQuality.Lossless), "v.mp4");
            var high = FfmpegArguments.BuildVideoPass(Job("h264_mp4", "h264_nvenc"), "v.mp4");

            Assert.AreEqual("lossless", ValueAfter(lossless, "-tune"));
            Assert.IsFalse(lossless.Contains("-cq"));
            Assert.AreEqual("19", ValueAfter(high, "-cq"));
            Assert.AreEqual("p7", ValueAfter(high, "-preset"));
        }

        [TestCase(VideoQuality.Lossless)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Quality_Losslesses_UseEachEncodersOwnSwitch(VideoQuality quality)
        {
            Assert.AreEqual("lossless=1",
                ValueAfter(FfmpegArguments.BuildVideoPass(Job("hevc_mp4", "libx265", quality), "v"), "-x265-params"));
            Assert.AreEqual("1",
                ValueAfter(FfmpegArguments.BuildVideoPass(Job("vp9_webm", "libvpx-vp9", quality), "v"), "-lossless"));
            Assert.AreEqual("0",
                ValueAfter(FfmpegArguments.BuildVideoPass(Job("av1_mp4", "libaom-av1", quality), "v"), "-crf"));
            Assert.AreEqual("24",
                ValueAfter(FfmpegArguments.BuildVideoPass(Job("av1_mp4", "libsvtav1", quality), "v"), "-crf"),
                "SVT-AV1 has no lossless mode; Lossless is High");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Quality_ProRes_MapsProfilesAndFullChromaTo4444()
        {
            var draft = FfmpegArguments.BuildVideoPass(Job("prores_mov", "prores_ks", VideoQuality.Draft), "v");
            var high = FfmpegArguments.BuildVideoPass(Job("prores_mov", "prores_ks"), "v");
            var full = FfmpegArguments.BuildVideoPass(Job("prores_mov", "prores_ks", VideoQuality.High, true), "v");

            Assert.AreEqual("0", ValueAfter(draft, "-profile:v"));
            Assert.AreEqual("3", ValueAfter(high, "-profile:v"));
            Assert.AreEqual("4", ValueAfter(full, "-profile:v"));
            StringAssert.EndsWith("format=yuv444p10le", ValueAfter(full, "-vf"));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FullChroma_IsIgnoredWhereTheEncoderCannot()
        {
            var x264 = FfmpegArguments.BuildVideoPass(Job("h264_mp4", "libx264", VideoQuality.High, true), "v");
            var qsv = FfmpegArguments.BuildVideoPass(Job("h264_mp4", "h264_qsv", VideoQuality.High, true), "v");

            StringAssert.EndsWith("format=yuv444p", ValueAfter(x264, "-vf"));
            StringAssert.EndsWith("format=nv12", ValueAfter(qsv, "-vf"));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Resolve_TakesTheFirstPresentEncoderAndDropsPresetsWithNone()
        {
            var presets = FfmpegArguments.Resolve(new HashSet<string> { "libx264", "h264_nvenc", "png", "libx265", "aac" });
            var ids = presets.Select(p => p.Id).ToList();

            CollectionAssert.AreEqual(new[] { "h264_mp4", "hevc_mp4", "png_sequence" }, ids);
            Assert.AreEqual("h264_nvenc", presets[0].Encoder, "hardware is preferred over software");
            Assert.AreEqual("libx265", presets[1].Encoder);
            Assert.IsTrue(presets[2].IsSequence);
            Assert.IsFalse(presets[2].SupportsQuality);
        }

        [TestCase("h264_mp4", "aac", true, false)]
        [TestCase("hevc_mp4", "aac", true, true)]
        [TestCase("prores_mov", "pcm_s16le", true, false)]
        [TestCase("vp9_webm", "libopus", false, false)]
        [TestCase("ffv1_mkv", "flac", false, false)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void MuxPass_CopiesVideoAndEncodesAudioForTheContainer(string presetId, string audio, bool fastStart,
            bool hvcTag)
        {
            var definition = FfmpegArguments.Find(presetId);
            var args = FfmpegArguments.BuildMuxPass("tmp/v." + definition.Extension, "tmp/a.wav",
                Job(presetId, definition.Encoders[0]));

            Assert.AreEqual("copy", ValueAfter(args, "-c:v"));
            Assert.AreEqual(audio, ValueAfter(args, "-c:a"));
            Assert.Contains("-shortest", args);
            Assert.AreEqual(fastStart, args.Contains("+faststart"));
            Assert.AreEqual(hvcTag, ValueAfter(args, "-tag:v") == "hvc1");
            Assert.AreEqual("out/final." + definition.Extension, args[args.Count - 1]);
        }

        [TestCase(VideoQuality.Draft, "36")]
        [TestCase(VideoQuality.High, "20")]
        [TestCase(VideoQuality.Lossless, "20")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Quality_Av1Nvenc_IsConstantQpNeverCq(VideoQuality quality, string qp)
        {
            var args = FfmpegArguments.BuildVideoPass(Job("av1_mp4", "av1_nvenc", quality), "v");

            Assert.AreEqual("constqp", ValueAfter(args, "-rc"));
            Assert.AreEqual(qp, ValueAfter(args, "-qp"));
            Assert.IsFalse(args.Contains("-cq"), "-cq makes a stream the libaom decoder rejects");
            Assert.IsFalse(args.Contains("-tune"), "the GPU refuses lossless AV1");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Resolve_DropsAFormatWhoseSoundEncoderIsMissing()
        {
            var ids = FfmpegArguments.Resolve(new HashSet<string> { "libx264", "flac" }).Select(p => p.Id).ToList();

            CollectionAssert.AreEqual(new[] { "h264_mkv", "flac_audio" }, ids,
                "no aac: MP4 is gone; no pcm_s16le: MOV is gone; flac keeps MKV and the FLAC sound export");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Definitions_AreUniqueAndEveryContainerCodecPairOnce()
        {
            var ids = FfmpegArguments.Definitions.Select(d => d.Id).ToList();
            var pairs = FfmpegArguments.Definitions.Select(d => d.Container + "/" + d.Codec).ToList();

            CollectionAssert.AllItemsAreUnique(ids);
            CollectionAssert.AllItemsAreUnique(pairs);
            CollectionAssert.IsSubsetOf(
                new[] { "h264_mp4", "hevc_mp4", "prores_mov", "vp9_webm", "av1_mp4", "ffv1_mkv", "png_sequence" }, ids,
                "the ids the first build wrote to local.json still resolve");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Gif_GoesThroughALosslessTempAndOnePalette()
        {
            var pass1 = FfmpegArguments.BuildVideoPass(Job("gif", "gif"), "tmp/video.mkv");
            var palette = FfmpegArguments.BuildPalettePass("tmp/video.mkv", "tmp/palette.png");
            var apply = FfmpegArguments.BuildPaletteUsePass("tmp/video.mkv", "tmp/palette.png", "tmp/video.gif");

            Assert.AreEqual("ffv1", ValueAfter(pass1, "-c:v"));
            Assert.AreEqual("vflip", ValueAfter(pass1, "-vf"));
            StringAssert.StartsWith("palettegen", ValueAfter(palette, "-vf"));
            StringAssert.Contains("paletteuse", ValueAfter(apply, "-lavfi"));
            Assert.AreEqual("0", ValueAfter(apply, "-loop"));
            Assert.AreEqual("tmp/video.gif", apply[apply.Count - 1]);
        }

        [TestCase("webp_anim", "libwebp_anim", "-loop")]
        [TestCase("apng", "apng", "-plays")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Animation_LoopsForeverAndCarriesNoSound(string presetId, string encoder, string loopFlag)
        {
            var job = Job(presetId, encoder);
            var args = FfmpegArguments.BuildVideoPass(job, "tmp/video");

            Assert.AreEqual(encoder, ValueAfter(args, "-c:v"));
            Assert.AreEqual("0", ValueAfter(args, loopFlag));
            Assert.Contains("-an", args);
            Assert.IsFalse(job.Preset.CarriesAudio);
        }

        [TestCase("jpeg_sequence", "mjpeg", "jpg")]
        [TestCase("webp_sequence", "libwebp", "webp")]
        [TestCase("tiff_sequence", "tiff", "tif")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Sequence_NamesEveryFrameWithItsFormatsExtension(string presetId, string encoder, string extension)
        {
            var args = FfmpegArguments.BuildVideoPass(Job(presetId, encoder), "out/seq");

            Assert.AreEqual(encoder, ValueAfter(args, "-c:v"));
            Assert.AreEqual("image2", args[args.LastIndexOf("-f") + 1]);
            StringAssert.EndsWith("frame_%06d." + extension, args[args.Count - 1]);
        }

        [TestCase("wav_audio", "pcm_s16le")]
        [TestCase("flac_audio", "flac")]
        [TestCase("mp3_audio", "libmp3lame")]
        [TestCase("opus_audio", "libopus")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SoundOnly_ConvertsTheWavAndRendersNoFrames(string presetId, string encoder)
        {
            var job = Job(presetId, encoder);
            var args = FfmpegArguments.BuildAudioPass("tmp/audio.wav", job);

            Assert.AreEqual("tmp/audio.wav", ValueAfter(args, "-i"));
            Assert.AreEqual(encoder, ValueAfter(args, "-c:a"));
            Assert.Contains("-vn", args);
            Assert.IsTrue(job.Preset.IsAudioOnly);
            Assert.Throws<System.InvalidOperationException>(() => FfmpegArguments.BuildVideoPass(job, "x"));
        }

        [TestCase(120, "frame_%06d.png")]
        [TestCase(999_999, "frame_%06d.png")]
        [TestCase(1_000_000, "frame_%07d.png")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SequencePattern_WidensOnlyPastAMillion(int frames, string expected)
        {
            Assert.AreEqual(expected, FfmpegArguments.SequencePattern(frames));
        }
    }
}