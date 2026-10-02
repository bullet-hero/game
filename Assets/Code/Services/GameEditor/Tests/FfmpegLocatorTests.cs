using System.Collections.Generic;
using System.IO;
using BH.Services.GameEditor.VideoExport.Ffmpeg;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    // The search ORDER is the contract: a manual path is the only candidate, then BH_FFMPEG, the tools
    // folder, PATH, and the installers' fixed places last. The probe cases need no ffmpeg on the
    // machine - they check the answers that do not depend on one.

    /// <summary> FfmpegLocator's search order, and FfmpegProbeRunner's answers without an ffmpeg. </summary>
    public class FfmpegLocatorTests
    {
        private static string Special(string name) => name == "LOCALAPPDATA" ? @"C:\Users\a\AppData\Local" :
            name == "ProgramFiles" ? @"C:\Program Files" : null;

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ManualPath_IsTheOnlyCandidate()
        {
            var candidates = FfmpegLocator.Candidates(FfmpegLocator.Os.Windows, @"  D:\tools\ffmpeg.exe ",
                @"E:\env\ffmpeg.exe", @"C:\data\tools", @"C:\bin", Special);

            CollectionAssert.AreEqual(new[] { @"D:\tools\ffmpeg.exe" }, candidates);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Windows_SearchesEnvThenToolsThenPathThenFixedPlaces()
        {
            var candidates = FfmpegLocator.Candidates(FfmpegLocator.Os.Windows, "", @"E:\env\ffmpeg.exe",
                @"C:\data\tools", @"C:\bin;""C:\quoted dir"";;C:\bin", Special);

            CollectionAssert.AreEqual(new[]
            {
                @"E:\env\ffmpeg.exe",
                Path.Combine(@"C:\data\tools", "ffmpeg.exe"),
                Path.Combine(@"C:\bin", "ffmpeg.exe"),
                Path.Combine(@"C:\quoted dir", "ffmpeg.exe"),
                Path.Combine(@"C:\Users\a\AppData\Local", @"Microsoft\WinGet\Links\ffmpeg.exe"),
                @"C:\ffmpeg\bin\ffmpeg.exe",
                Path.Combine(@"C:\Program Files", @"ffmpeg\bin\ffmpeg.exe"),
            }, candidates, "duplicates dropped, quotes stripped, empty entries skipped");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void MacOs_EndsInHomebrewPlacesBecauseAGuiAppHasNoShellPath()
        {
            var candidates = FfmpegLocator.Candidates(FfmpegLocator.Os.MacOs, null, null, null, "/usr/bin:/bin",
                _ => null);

            CollectionAssert.AreEqual(new[]
            {
                Path.Combine("/usr/bin", "ffmpeg"), Path.Combine("/bin", "ffmpeg"), "/opt/homebrew/bin/ffmpeg",
                "/usr/local/bin/ffmpeg",
            }, candidates);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FirstExisting_TakesTheFirstThatExists()
        {
            var existing = new HashSet<string> { "b", "c" };

            Assert.AreEqual("b", FfmpegLocator.FirstExisting(new[] { "a", "b", "c" }, existing.Contains));
            Assert.IsNull(FfmpegLocator.FirstExisting(new[] { "a" }, existing.Contains));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Probe_MissingManualPath_IsNotFoundAndNamesThePath()
        {
            var missing = Path.Combine(Path.GetTempPath(), "bh-no-such-dir", "ffmpeg.exe");
            var result = FfmpegProbeRunner.Run(new FfmpegProbeRunner.Inputs(FfmpegLocator.Os.Windows, missing, null,
                null, null, Path.GetTempPath()));

            Assert.AreEqual(FfmpegStatus.NotFound, result.Status);
            Assert.IsTrue(result.IsManual);
            Assert.AreEqual(missing, result.Path);
            CollectionAssert.AreEqual(new[] { missing }, result.Searched);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Probe_AFileThatIsNotFfmpeg_IsFailedNotThrown()
        {
            // A file that exists and is not an executable at all: the start itself fails, and the
            // probe must answer Failed with the reason rather than let the exception out.
            var notAProgram = Path.Combine(Path.GetTempPath(), "bh-not-ffmpeg-" + Path.GetRandomFileName() + ".txt");
            File.WriteAllText(notAProgram, "not a program");
            try
            {
                var result = FfmpegProbeRunner.Run(new FfmpegProbeRunner.Inputs(FfmpegLocator.Os.Windows, notAProgram,
                    null, null, null, Path.GetTempPath()));

                Assert.AreEqual(FfmpegStatus.Failed, result.Status);
                Assert.IsFalse(string.IsNullOrEmpty(result.ErrorText));
                Assert.IsEmpty(result.Presets);
            }
            finally
            {
                File.Delete(notAProgram);
            }
        }

        [TestCase("h264_nvenc", true, "format=yuv420p")]
        [TestCase("h264_qsv", true, "format=nv12")]
        [TestCase("h264_mf", true, "format=nv12")]
        [TestCase("libx264", false, "format=yuv420p")]
        [TestCase("prores_ks", false, "format=yuv422p10le")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EncoderTest_UsesTheExportsOwnPixelFormat(string encoder, bool hardware, string filter)
        {
            var args = FfmpegArguments.BuildEncoderTest(encoder);

            Assert.AreEqual(hardware, FfmpegArguments.IsHardware(encoder));
            Assert.AreEqual(filter, args[args.IndexOf("-vf") + 1]);
            Assert.AreEqual(encoder, args[args.IndexOf("-c:v") + 1]);
            Assert.AreEqual("lavfi", args[args.IndexOf("-f") + 1]);
            Assert.AreEqual("null", args[args.LastIndexOf("-f") + 1]);
        }
    }
}
