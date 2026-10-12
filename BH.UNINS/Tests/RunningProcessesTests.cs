using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using NUnit.Framework;

namespace BH.UNINS.Tests
{
    public class RunningProcessesTests
    {
        [TestCase(@"C:\Games\BH\Bullet Hero.exe", @"C:\Games\BH", true)]
        [TestCase(@"C:\Games\BH\sub\BH.MCP.exe", @"C:\Games\BH\", true)]
        [TestCase(@"C:\Games\BH2\Bullet Hero.exe", @"C:\Games\BH", false)]
        [TestCase(@"C:\Games\Bullet Hero.exe", @"C:\Games\BH", false)]
        [TestCase(null, @"C:\Games\BH", false)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void IsInside_MatchesOnlyTheFolderAndBelow(string path, string folder, bool expected)
        {
            Assume.That(OperatingSystem.IsWindows(), "Windows paths");

            Assert.AreEqual(expected, RunningProcesses.IsInside(path, folder));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CloseRank_PutsTheGameLast()
        {
            Assert.Less(RunningProcesses.CloseRank("BH.MCP", "Bullet Hero"),
                RunningProcesses.CloseRank("bullet hero", "Bullet Hero"));
        }

        // A windowed stand-in for the game (asked to quit) and a windowless one for BH.MCP (ended).
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void CloseAll_ClosesHelpersFirst_ThenTheGame()
        {
            Assume.That(OperatingSystem.IsWindows(), "the stand-ins are Windows programs");

            var folder = Path.Combine(Path.GetTempPath(), "BH_UninsProcesses_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            var system = Environment.GetFolderPath(Environment.SpecialFolder.System);
            var game = Path.Combine(folder, "Bullet Hero.exe");
            var helper = Path.Combine(folder, "BH.MCP.exe");
            File.Copy(Path.Combine(system, "WindowsPowerShell", "v1.0", "powershell.exe"), game);
            File.Copy(Path.Combine(system, "PING.EXE"), helper);

            var started = new[]
            {
                Start(game, "-NoProfile", "-Command",
                    "Add-Type -AssemblyName System.Windows.Forms; " +
                    "[Windows.Forms.Application]::Run((New-Object Windows.Forms.Form))"),
                Start(helper, "-t", "127.0.0.1"),
            };

            try
            {
                WaitForWindow(started[0]);
                var log = new StringWriter();

                var left = RunningProcesses.CloseAll(folder, "Bullet Hero", log);

                CollectionAssert.IsEmpty(left, log.ToString());
                StringAssert.Contains("BH.MCP - ended", log.ToString());
                StringAssert.Contains("Bullet Hero - closed", log.ToString());
                Assert.Less(log.ToString().IndexOf("closing BH.MCP", StringComparison.Ordinal),
                    log.ToString().IndexOf("closing Bullet Hero", StringComparison.Ordinal));
                Assert.IsTrue(started[0].HasExited && started[1].HasExited);
            }
            finally
            {
                foreach (var process in started)
                {
                    if (!process.HasExited) process.Kill();
                    process.WaitForExit();
                    process.Dispose();
                }

                Directory.Delete(folder, true);
            }
        }

        private static Process Start(string path, params string[] arguments)
        {
            var start = new ProcessStartInfo(path) { UseShellExecute = false, CreateNoWindow = true };
            foreach (var argument in arguments) start.ArgumentList.Add(argument);
            return Process.Start(start);
        }

        private static void WaitForWindow(Process process)
        {
            for (var i = 0; i < 100 && process.MainWindowHandle == IntPtr.Zero; i++)
            {
                Thread.Sleep(100);
                process.Refresh();
            }

            Assert.AreNotEqual(IntPtr.Zero, process.MainWindowHandle, "the stand-in game opened no window");
        }
    }
}
