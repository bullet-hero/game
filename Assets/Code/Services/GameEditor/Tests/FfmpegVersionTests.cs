using BH.Services.GameEditor.VideoExport.Ffmpeg;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    // Every line below is the shape a real build prints (see FfmpegVersion's header). The gate is
    // FfmpegRules.MinMajor.MinMinor; a git build has no number and is accepted as a dev build.

    /// <summary> FfmpegVersion: parsing <c>ffmpeg -version</c>'s first line, and the minimum. </summary>
    public class FfmpegVersionTests
    {
        [TestCase("ffmpeg version 7.1.1-full_build-www.gyan.dev Copyright (c) 2000-2025 the FFmpeg developers", 7, 1, 1)]
        [TestCase("ffmpeg version n7.1 Copyright (c) 2000-2024 the FFmpeg developers", 7, 1, 0)]
        [TestCase("ffmpeg version 8.0-essentials_build-www.gyan.dev Copyright (c) 2000-2025", 8, 0, 0)]
        [TestCase("ffmpeg version 7.0.2-static https://johnvansickle.com/ffmpeg/", 7, 0, 2)]
        [TestCase("ffmpeg version 6.1.1-3ubuntu5 Copyright (c) 2000-2023 the FFmpeg developers", 6, 1, 1)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryParse_Release_ReadsTheNumber(string line, int major, int minor, int patch)
        {
            Assert.IsTrue(FfmpegVersion.TryParse(line, out var version));
            Assert.IsFalse(version.IsDevBuild);
            Assert.AreEqual(major, version.Major);
            Assert.AreEqual(minor, version.Minor);
            Assert.AreEqual(patch, version.Patch);
        }

        [TestCase("ffmpeg version N-118215-g1234abcd-20250101 Copyright (c) 2000-2025 the FFmpeg developers")]
        [TestCase("ffmpeg version 2025-01-01-git-1234abcd-full_build-www.gyan.dev Copyright (c) 2000-2025")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryParse_GitBuild_IsAnAcceptedDevBuild(string line)
        {
            Assert.IsTrue(FfmpegVersion.TryParse(line, out var version));
            Assert.IsTrue(version.IsDevBuild);
            Assert.IsTrue(version.IsSupported);
        }

        [TestCase("ffmpeg version 7.0 Copyright", true)]
        [TestCase("ffmpeg version 7.1.1-full_build-www.gyan.dev Copyright", true)]
        [TestCase("ffmpeg version 8.0-essentials_build-www.gyan.dev Copyright", true)]
        [TestCase("ffmpeg version 6.1.1-3ubuntu5 Copyright", false)]
        [TestCase("ffmpeg version 4.4.2-0ubuntu0.22.04.1 Copyright", false)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void IsSupported_FollowsTheMinimum(string line, bool supported)
        {
            Assert.IsTrue(FfmpegVersion.TryParse(line, out var version));
            Assert.AreEqual(supported, version.IsSupported);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("ffprobe version 7.1 Copyright")]
        [TestCase("'ffmpeg' is not recognized as an internal or external command")]
        [TestCase("ffmpeg version  Copyright")]
        [TestCase("ffmpeg version unknown-build Copyright")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryParse_NotAVersionLine_IsFalse(string line)
        {
            Assert.IsFalse(FfmpegVersion.TryParse(line, out _));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Display_ShowsTheNumberOrTheRawToken()
        {
            FfmpegVersion.TryParse("ffmpeg version 7.1.1-full_build Copyright", out var release);
            FfmpegVersion.TryParse("ffmpeg version 8.0-essentials_build Copyright", out var noPatch);
            FfmpegVersion.TryParse("ffmpeg version N-118215-g1234abcd Copyright", out var dev);

            Assert.AreEqual("7.1.1", release.Display);
            Assert.AreEqual("8.0", noPatch.Display);
            Assert.AreEqual("N-118215-g1234abcd", dev.Display);
        }
    }
}
