using System.Collections.Generic;
using System.IO;
using BH.Services.GameEditor.VideoExport.Native;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    // The quoting is pure and is pinned on every platform. The process cases start the OS's own shell
    // (cmd.exe / /bin/sh), which every desktop has, so they need no ffmpeg on the machine running them.

    /// <summary> NativeProcess: Windows argument quoting, and a real child's exit code, stdout file,
    /// stdin pipe and kill. </summary>
    public class NativeProcessTests
    {
        private string _folder;

        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "bh-native-process-tests", Path.GetRandomFileName());
            Directory.CreateDirectory(_folder);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        #region Quoting

        [TestCase("plain", "plain")]
        [TestCase("", "\"\"")]
        [TestCase("with space", "\"with space\"")]
        [TestCase("say \"hi\"", "\"say \\\"hi\\\"\"")]
        [TestCase(@"C:\Program Files\ffmpeg\", "\"C:\\Program Files\\ffmpeg\\\\\"")]
        [TestCase(@"a\\b", @"a\\b")]
        [TestCase(@"a\""b", "\"a\\\\\\\"b\"")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void QuoteWindowsArgument_RoundTripsThroughArgvRules(string arg, string expected)
        {
            Assert.AreEqual(expected, NativeProcess.QuoteWindowsArgument(arg));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void BuildWindowsCommandLine_QuotesOnlyWhatNeedsIt()
        {
            var line = NativeProcess.BuildWindowsCommandLine(@"C:\ff mpeg\ffmpeg.exe",
                new[] { "-s", "64x64", "out file.mp4" });
            Assert.AreEqual("\"C:\\ff mpeg\\ffmpeg.exe\" -s 64x64 \"out file.mp4\"", line);
        }

        #endregion

        #region A real child

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Start_ReportsExitCodeAndWritesStdoutToFile()
        {
            var stdout = Path.Combine(_folder, "out.txt");
            using var process = NativeProcess.Start(Shell, Script("echo hello& exit 3", "echo hello; exit 3"),
                false, stdout, null);

            Assert.IsTrue(process.WaitForExit(10000), "the child did not exit");
            Assert.AreEqual(3, process.ExitCode);
            StringAssert.StartsWith("hello", File.ReadAllText(stdout));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void StandardInput_ReachesTheChildAndClosingItEndsTheInput()
        {
            var stdout = Path.Combine(_folder, "echo.txt");
            using var process = NativeProcess.Start(Shell, Script("more", "cat"), true, stdout, null);

            var bytes = System.Text.Encoding.ASCII.GetBytes("piped line\n");
            process.StandardInput.Write(bytes, 0, bytes.Length);
            process.StandardInput.Dispose();

            Assert.IsTrue(process.WaitForExit(10000), "closing stdin did not end the child's input");
            StringAssert.StartsWith("piped line", File.ReadAllText(stdout));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Kill_EndsAChildThatWouldNotExitOnItsOwn()
        {
            using var process = NativeProcess.Start(Shell, Script("ping -n 30 127.0.0.1", "sleep 30"), false,
                null, null);

            Assert.IsFalse(process.WaitForExit(100));
            process.Kill();
            Assert.IsTrue(process.WaitForExit(10000), "the child survived Kill");
            Assert.AreNotEqual(0, process.ExitCode);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Start_MissingExecutable_Throws()
        {
            Assert.Throws<IOException>(() =>
                NativeProcess.Start(Path.Combine(_folder, "no-such-program"), new string[0], false, null, null));
        }

        #endregion

#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        private const string Shell = "cmd.exe";
        private static IReadOnlyList<string> Script(string windows, string posix) => new[] { "/c", windows };
#else
        private const string Shell = "/bin/sh";
        private static IReadOnlyList<string> Script(string windows, string posix) => new[] { "-c", posix };
#endif
    }
}
