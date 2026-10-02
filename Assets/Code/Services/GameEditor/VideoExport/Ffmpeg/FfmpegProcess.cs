using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using BH.Services.GameEditor.VideoExport.Native;

namespace BH.Services.GameEditor.VideoExport.Ffmpeg
{
    /// <summary> A run of ffmpeg that did not end in an exit code: it would not start, it ran past its
    /// time, or it was cancelled. The process is already killed when this is thrown. </summary>
    public sealed class FfmpegProcessException : Exception
    {
        public FfmpegProcessException(string message, Exception inner = null) : base(message, inner)
        {
        }
    }

    // ONE WAY TO RUN ffmpeg TO COMPLETION, so that "a started process is always killed and disposed
    // on every exit path" (the plan's error-handling requirement) is true in one place rather than in
    // every caller. Every outcome that is not an exit code becomes FfmpegProcessException; nothing
    // here returns with a child still alive.

    /// <summary> Runs ffmpeg to its exit, blocking the calling thread - never call it on the main one. </summary>
    public static class FfmpegProcess
    {
        private const int PollMs = 100;

        /// <summary> Runs <paramref name="exe"/> and returns its exit code. A negative
        /// <paramref name="timeoutMs"/> waits as long as it takes, still honouring
        /// <paramref name="token"/>. </summary>
        public static int Run(string exe, IReadOnlyList<string> args, string stdoutFile, string stderrFile,
            int timeoutMs, CancellationToken token)
        {
            NativeProcess process;
            try
            {
                process = NativeProcess.Start(exe, args, false, stdoutFile, stderrFile);
            }
            catch (Exception e)
            {
                throw new FfmpegProcessException("Could not start " + exe + ": " + e.Message, e);
            }

            using (process)
            {
                try
                {
                    var waited = 0;
                    while (!process.WaitForExit(PollMs))
                    {
                        waited += PollMs;
                        if (token.IsCancellationRequested) throw new FfmpegProcessException("Cancelled.");
                        if (timeoutMs >= 0 && waited >= timeoutMs)
                            throw new FfmpegProcessException($"{Path.GetFileName(exe)} did not finish in {timeoutMs} ms.");
                    }

                    return process.ExitCode;
                }
                catch
                {
                    KillQuietly(process);
                    throw;
                }
            }
        }

        /// <summary> Ends a child without letting a failure to do so mask the error being reported. </summary>
        public static void KillQuietly(NativeProcess process)
        {
            try
            {
                process?.Kill();
                process?.WaitForExit(2000);
            }
            catch (Exception)
            {
                // Already gone, or the OS refused - either way there is nothing left to do.
            }
        }

        /// <summary> The last <paramref name="lines"/> non-empty lines of a log file; empty when it
        /// cannot be read. </summary>
        public static string Tail(string file, int lines)
        {
            try
            {
                if (string.IsNullOrEmpty(file) || !File.Exists(file)) return string.Empty;

                var all = File.ReadAllLines(file);
                var kept = new List<string>(lines);
                for (var i = all.Length - 1; i >= 0 && kept.Count < lines; i--)
                    if (!string.IsNullOrWhiteSpace(all[i]))
                        kept.Insert(0, all[i].TrimEnd());
                return string.Join("\n", kept);
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        /// <summary> The first line of a file, or null when it cannot be read. </summary>
        public static string FirstLine(string file)
        {
            try
            {
                if (!File.Exists(file)) return null;
                using var reader = new StreamReader(file);
                return reader.ReadLine();
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
