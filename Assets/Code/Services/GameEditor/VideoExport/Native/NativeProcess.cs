using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace BH.Services.GameEditor.VideoExport.Native
{
    // WHY THIS EXISTS AT ALL: System.Diagnostics.Process does not work in an IL2CPP player under this
    // project's NET_Standard_2_0 profile - measured, and recorded in Core's PathUtils.OpenFolder. It
    // fails in a PLAYER while working perfectly in the Editor, so the Editor is NOT allowed its own
    // path here either: the code that ships is the code every Editor session exercises.
    //
    // BOTH PLATFORM HALVES COMPILE EVERYWHERE, and only the dispatch below is conditional. A DllImport
    // binds lazily, on the first call, so a kernel32 declaration costs nothing on Linux and a libc one
    // nothing on Windows - while a half hidden behind its own #if would be code nobody on the author's
    // machine ever compiles until a Mac build breaks on it.
    //
    // STDOUT AND STDERR GO TO FILES, NEVER TO PIPES. Only stdin is a pipe. A child that writes more
    // than a pipe buffer to an unread stdout blocks forever, and ffmpeg's stderr grows without bound on
    // a long encode; a file has neither failure, and the caller reads it after the exit.

    /// <summary> A child process started through the OS's own API (CreateProcessW / posix_spawnp),
    /// with stdin optionally piped and stdout/stderr redirected to files. </summary>
    public abstract class NativeProcess : IDisposable
    {
        /// <summary> Whether this platform can start a process at all. </summary>
        public static bool IsSupported
        {
            get
            {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN || UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX || UNITY_STANDALONE_LINUX || UNITY_EDITOR_LINUX
                return true;
#else
                return false;
#endif
            }
        }

        /// <summary> Starts <paramref name="exe"/> with <paramref name="args"/> passed verbatim, one
        /// element per argument. A null log path discards that stream. Throws on failure, with the
        /// OS error in the message. </summary>
        public static NativeProcess Start(string exe, IReadOnlyList<string> args, bool pipeStdin,
            string stdoutFile, string stderrFile)
        {
            if (string.IsNullOrEmpty(exe)) throw new ArgumentException("No executable.", nameof(exe));
            args ??= Array.Empty<string>();
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            return NativeProcessWindows.Spawn(exe, args, pipeStdin, stdoutFile, stderrFile);
#elif UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX || UNITY_STANDALONE_LINUX || UNITY_EDITOR_LINUX
            return NativeProcessPosix.Spawn(exe, args, pipeStdin, stdoutFile, stderrFile);
#else
            throw new PlatformNotSupportedException("Starting a process is not supported on this platform.");
#endif
        }

        /// <summary> The write end of the child's stdin; null unless it was started with a pipe.
        /// Disposing it is what tells the child its input ended. </summary>
        public abstract Stream StandardInput { get; }

        /// <summary> Whether the child has exited within <paramref name="milliseconds"/>
        /// (0 = poll, negative = wait forever). </summary>
        public abstract bool WaitForExit(int milliseconds);

        /// <summary> The exit code; valid only after <see cref="WaitForExit"/> returned true. A child
        /// ended by a signal reports 128 + the signal number, as a shell does. </summary>
        public abstract int ExitCode { get; }

        /// <summary> Ends the child at once. Safe to call after it has exited. </summary>
        public abstract void Kill();

        public abstract void Dispose();

        /// <summary> One argument quoted for a Windows command line so that CommandLineToArgvW (and the
        /// MSVC runtime, which ffmpeg uses) reads it back unchanged: backslashes are literal except
        /// in front of a quote, where they are doubled. </summary>
        public static string QuoteWindowsArgument(string arg)
        {
            if (arg == null) arg = string.Empty;
            if (arg.Length > 0 && arg.IndexOfAny(QuoteTriggers) < 0) return arg;

            var sb = new StringBuilder(arg.Length + 2);
            sb.Append('"');
            var backslashes = 0;
            foreach (var c in arg)
            {
                if (c == '\\')
                {
                    backslashes++;
                    continue;
                }

                if (c == '"')
                {
                    sb.Append('\\', backslashes * 2 + 1);
                    sb.Append('"');
                }
                else
                {
                    sb.Append('\\', backslashes);
                    sb.Append(c);
                }

                backslashes = 0;
            }

            // Doubled before the closing quote, or the last one would escape it.
            sb.Append('\\', backslashes * 2);
            sb.Append('"');
            return sb.ToString();
        }

        /// <summary> The whole Windows command line: the executable first, then every argument. </summary>
        public static string BuildWindowsCommandLine(string exe, IReadOnlyList<string> args)
        {
            var sb = new StringBuilder();
            sb.Append(QuoteWindowsArgument(exe));
            foreach (var arg in args)
            {
                sb.Append(' ');
                sb.Append(QuoteWindowsArgument(arg));
            }

            return sb.ToString();
        }

        private static readonly char[] QuoteTriggers = { ' ', '\t', '\n', '\v', '"' };
    }
}
