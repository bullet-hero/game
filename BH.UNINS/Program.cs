using System;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace BH.UNINS
{
    // Fully automatic: no question is asked. The player's data (levels, settings, statistics) lives in the
    // OS's data folder, never here, and is not touched.

    /// <summary> Removes the game it sits beside, then itself. </summary>
    public static class Program
    {
        // How long the window stays open on the result before it closes on its own.
        private const int CloseDelayMilliseconds = 5000;
        private const int FailureCloseDelayMilliseconds = 30000;

        public static int Main()
        {
            var self = Path.GetFullPath(Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "unins000"));
            var folder = Path.GetDirectoryName(self);
            var code = Run(folder, out var manifest);

            // Before the wait, not after: a player closing the window on the result kills this process.
            if (code == 0) RemoveSelf(folder, self, manifest);
            Thread.Sleep(code == 0 ? CloseDelayMilliseconds : FailureCloseDelayMilliseconds);
            return code;
        }

        private static int Run(string folder, out UninstallManifest manifest)
        {
            try
            {
                manifest = UninstallManifest.Parse(File.ReadAllText(Path.Combine(folder, UninstallManifest.FileName)));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is FormatException)
            {
                manifest = null;
                Console.WriteLine($"No game to remove here: {e.Message}");
                Console.WriteLine("Nothing was removed.");
                return 1;
            }

            Console.WriteLine($"Removing {manifest.Product} from {folder}");
            Console.WriteLine("Your levels, settings and statistics are kept.");

            if (IsRunning(manifest.Product, folder))
            {
                Console.WriteLine($"{manifest.Product} is running. Close it, then start the uninstaller again.");
                Console.WriteLine("Nothing was removed.");
                return 2;
            }

            var failed = Uninstaller.RemoveEntries(folder, manifest, Console.Out);
            if (failed.Count > 0)
            {
                Console.WriteLine($"{failed.Count} item(s) could not be removed; delete them by hand.");
                return 3;
            }

            Console.WriteLine($"{manifest.Product} is removed.");
            return 0;
        }

        // A running player holds its files open; a half-removed game is worse than none removed.
        private static bool IsRunning(string product, string folder)
        {
            var prefix = folder.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            foreach (var process in Process.GetProcessesByName(product))
            {
                using (process)
                {
                    try
                    {
                        var path = process.MainModule?.FileName;
                        if (path != null && Path.GetFullPath(path).StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                            return true;
                    }
                    catch (Exception e) when (e is InvalidOperationException ||
                                              e is System.ComponentModel.Win32Exception ||
                                              e is NotSupportedException)
                    {
                        // Exited meanwhile, or another user's process.
                    }
                }
            }

            return false;
        }

        // A running binary can unlink itself on Linux and macOS; Windows locks it, so a hidden PowerShell waits
        // for this process to end, however it ends, and deletes it, then the folder if nothing is left in it.
        private static void RemoveSelf(string folder, string self, UninstallManifest manifest)
        {
            TryDelete(Path.Combine(folder, UninstallManifest.FileName));
            foreach (var name in manifest.Uninstaller)
            {
                var path = Path.Combine(folder, name);
                if (!string.Equals(path, self, StringComparison.OrdinalIgnoreCase)) TryDelete(path);
            }

            if (!OperatingSystem.IsWindows())
            {
                TryDelete(self);
                Uninstaller.RemoveIfEmpty(folder);
                return;
            }

            var script = $"Wait-Process -Id {Environment.ProcessId} -ErrorAction SilentlyContinue; " +
                         $"Remove-Item -LiteralPath {Quote(self)} -Force -ErrorAction SilentlyContinue; " +
                         $"if (-not (Get-ChildItem -LiteralPath {Quote(folder)} -Force)) " +
                         $"{{ Remove-Item -LiteralPath {Quote(folder)} -Force }}";
            var shell = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),
                "WindowsPowerShell", "v1.0", "powershell.exe");
            var start = new ProcessStartInfo(shell)
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                WorkingDirectory = Path.GetTempPath(),
            };
            foreach (var argument in new[]
                     {
                         "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-Command", script,
                     })
                start.ArgumentList.Add(argument);

            try
            {
                Process.Start(start)?.Dispose();
            }
            catch (Exception e) when (e is System.ComponentModel.Win32Exception || e is InvalidOperationException)
            {
                Console.WriteLine($"The uninstaller could not remove itself: {e.Message}");
            }
        }

        // A PowerShell single-quoted literal: nothing in it expands, a quote is doubled.
        private static string Quote(string text) => "'" + text.Replace("'", "''") + "'";

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // Left behind; the folder then stays, which is harmless.
            }
        }
    }
}
