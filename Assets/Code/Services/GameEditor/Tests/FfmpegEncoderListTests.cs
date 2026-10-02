using BH.Services.GameEditor.VideoExport.Ffmpeg;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    /// <summary> FfmpegEncoderList: <c>-hide_banner -encoders</c> output into encoder names. </summary>
    public class FfmpegEncoderListTests
    {
        // Captured from ffmpeg 8.0-essentials_build-www.gyan.dev (Windows), trimmed; CRLF as Windows prints it.
        private const string Sample =
            "Encoders:\r\n" +
            " V..... = Video\r\n" +
            " A..... = Audio\r\n" +
            " S..... = Subtitle\r\n" +
            " .F.... = Frame-level multithreading\r\n" +
            " ..S... = Slice-level multithreading\r\n" +
            " ...X.. = Codec is experimental\r\n" +
            " ....B. = Supports draw_horiz_band\r\n" +
            " .....D = Supports direct rendering method 1\r\n" +
            " ------\r\n" +
            " V....D a64multi             Multicolor charset for Commodore 64 (codec a64_multi)\r\n" +
            " V....D libx264              libx264 H.264 / AVC / MPEG-4 AVC / MPEG-4 part 10 (codec h264)\r\n" +
            " V....D h264_nvenc           NVIDIA NVENC H.264 encoder (codec h264)\r\n" +
            " V..... h264_qsv             H.264 / AVC / MPEG-4 AVC / MPEG-4 part 10 (Intel Quick Sync Video acceleration) (codec h264)\r\n" +
            " VF...D png                  PNG (Portable Network Graphics) image\r\n" +
            " VFS... prores_ks            Apple ProRes (iCodec Pro) (codec prores)\r\n" +
            " V....D libvpx-vp9           libvpx VP9 (codec vp9)\r\n" +
            " A....D aac                  AAC (Advanced Audio Coding)\r\n" +
            " A....D libopus              libopus Opus (codec opus)\r\n" +
            " S..... srt                  SubRip subtitle\r\n";

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Parse_ReadsEveryEncoderAfterTheSeparator()
        {
            var encoders = FfmpegEncoderList.Parse(Sample);

            CollectionAssert.AreEquivalent(new[]
            {
                "a64multi", "libx264", "h264_nvenc", "h264_qsv", "png", "prores_ks", "libvpx-vp9", "aac", "libopus",
                "srt",
            }, encoders);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Parse_SkipsTheLegend()
        {
            var encoders = FfmpegEncoderList.Parse(Sample);

            Assert.IsFalse(encoders.Contains("="));
            Assert.IsFalse(encoders.Contains("Video"));
            Assert.IsFalse(encoders.Contains("------"));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("Encoders:\n V..... = Video\n")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Parse_NoSeparator_IsEmpty(string text)
        {
            Assert.IsEmpty(FfmpegEncoderList.Parse(text));
        }
    }
}
