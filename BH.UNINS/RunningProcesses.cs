using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace BH.UNINS
{
    // A running process holds its files open, so all started from the folder close before a file goes: helpers
    // first (BH.MCP, a client of the game), the game last. The game is asked to quit, as its close button does,
    // so it writes what it keeps; only one that will not quit is ended by force.

    /// <summary> Closes every process whose executable lies in the game's folder. </summary>
    public static class RunningProcesses
    {
        /// <summary> How long a process asked to quit gets before it is ended by force. </summary>
        public const int QuitMilliseconds = 15000;

        /// <summary> How long a process ended by force gets to be gone. </summary>
        public const int KillMilliseconds = 5000;

        private const int SignalTerminate = 15;

        /// <summary> Closes each process running from <paramref name="folder"/>, the
        /// <paramref name="product"/> last, reporting each to <paramref name="log"/>. </summary>
        /// <returns> The processes still running, as "name (pid)". </returns>
        public static List<string> CloseAll(string folder, string product, TextWriter log)
        {
            var found = Find(folder);
            found.Sort((a, b) => CloseRank(a.Name, product).CompareTo(CloseRank(b.Name, product)));

            var left = new List<string>();
            foreach (var entry in found)
            {
                using (entry.Process)
                {
                    if (!Close(entry, log)) left.Add($"{entry.Name} ({entry.Id})");
                }
            }

            return left;
        }

        /// <summary> Whether <paramref name="path"/> lies inside <paramref name="folder"/>, at any depth.
        /// </summary>
        public static bool IsInside(string path, string folder)
        {
            if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(folder)) return false;

            var prefix = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                         + Path.DirectorySeparatorChar;
            return Path.GetFullPath(path).StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary> The order processes are closed in: the game after everything else. </summary>
        public static int CloseRank(string processName, string product)
            => string.Equals(processName, product, StringComparison.OrdinalIgnoreCase) ? 1 : 0;

        private static List<Entry> Find(string folder)
        {
            var found = new List<Entry>();
            var self = Environment.ProcessId;
            foreach (var process in Process.GetProcesses())
            {
                if (process.Id != self && IsInside(PathOf(process), folder))
                {
                    try
                    {
                        found.Add(new Entry(process));
                        continue;
                    }
                    catch (InvalidOperationException)
                    {
                        // Exited between the two reads.
                    }
                }

                process.Dispose();
            }

            return found;
        }

        private static bool Close(Entry entry, TextWriter log)
        {
            var process = entry.Process;
            try
            {
                if (process.HasExited) return true;

                log.WriteLine($"  closing {entry.Name} ({entry.Id})");
                if (AskToQuit(process) && process.WaitForExit(QuitMilliseconds))
                {
                    log.WriteLine($"  {entry.Name} - closed");
                    return true;
                }

                process.Kill();
                if (process.WaitForExit(KillMilliseconds))
                {
                    log.WriteLine($"  {entry.Name} - ended");
                    return true;
                }
            }
            catch (InvalidOperationException)
            {
                return true;
            }
            catch (Win32Exception e)
            {
                log.WriteLine($"  {entry.Name} - could not be closed: {e.Message}");
                return false;
            }

            log.WriteLine($"  {entry.Name} - still running");
            return false;
        }

        // The window's close message on Windows; SIGTERM elsewhere, which the player treats as a quit.
        private static bool AskToQuit(Process process)
        {
            try
            {
                return OperatingSystem.IsWindows()
                    ? process.CloseMainWindow()
                    : kill(process.Id, SignalTerminate) == 0;
            }
            catch (Exception e) when (e is PlatformNotSupportedException || e is DllNotFoundException ||
                                      e is EntryPointNotFoundException)
            {
                return false;
            }
        }

        // Exited meanwhile, or another user's process: either way not one of ours to close.
        private static string PathOf(Process process)
        {
            try
            {
                return process.MainModule?.FileName;
            }
            catch (Exception e) when (e is InvalidOperationException || e is Win32Exception ||
                                      e is NotSupportedException)
            {
                return null;
            }
        }

        [DllImport("libc", SetLastError = true)]
        private static extern int kill(int pid, int signal);

        // The name and id are read while the process lives; both throw once it has exited.
        private readonly struct Entry
        {
            public readonly Process Process;
            public readonly string Name;
            public readonly int Id;

            public Entry(Process process)
            {
                Process = process;
                Name = process.ProcessName;
                Id = process.Id;
            }
        }
    }
}
