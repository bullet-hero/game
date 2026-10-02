using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace BH.Services.GameEditor.VideoExport.Native
{
    // EVERY DESCRIPTOR THIS FILE OPENS IS CLOSE-ON-EXEC, the child's three included. posix_spawn's dup2
    // action clears the flag on the TARGET descriptor (0, 1, 2) only, so the child gets exactly its
    // three streams and nothing else - in particular never a copy of the pipe's write end, which would
    // keep its own stdin open and make ffmpeg wait for an end of input that never comes.
    //
    // SIGPIPE IS IGNORED FOR THE PROCESS'S LIFETIME. Writing to a pipe whose reader died raises it, and
    // its default action kills the writer - the whole game. Ignored, the same write fails with EPIPE,
    // which StandardInput turns into an IOException: "the child exited", an ordinary failure.
    //
    // The numbers that differ between macOS and Linux (open flags, the libc name) are chosen at
    // runtime by RuntimeInformation, not by #if, so this file compiles - and is checked - on Windows
    // too. Nothing here has been run on macOS or Linux by the session that wrote it.

    /// <summary> <see cref="NativeProcess"/> over libc: pipe, open, posix_spawnp, waitpid. </summary>
    internal sealed class NativeProcessPosix : NativeProcess
    {
        private static readonly object StartLock = new();
        private static bool _sigpipeIgnored;

        private readonly int _pid;
        private PipeStream _stdin;
        private int _exitCode;
        private bool _exited;

        private NativeProcessPosix(int pid, PipeStream stdin)
        {
            _pid = pid;
            _stdin = stdin;
        }

        public override Stream StandardInput => _stdin;

        public override int ExitCode => _exitCode;

        private static bool IsMac => RuntimeInformation.IsOSPlatform(OSPlatform.OSX);

        public static NativeProcess Spawn(string exe, IReadOnlyList<string> args, bool pipeStdin,
            string stdoutFile, string stderrFile)
        {
            lock (StartLock)
            {
                if (!_sigpipeIgnored)
                {
                    Libc.IgnoreSigpipe();
                    _sigpipeIgnored = true;
                }

                var childIn = -1;
                var parentIn = -1;
                var childOut = -1;
                var childErr = -1;
                var actions = IntPtr.Zero;
                try
                {
                    if (pipeStdin)
                    {
                        var fds = new int[2];
                        if (Libc.Pipe(fds) != 0) throw Fail("pipe");
                        childIn = fds[0];
                        parentIn = fds[1];
                        SetCloseOnExec(childIn);
                        SetCloseOnExec(parentIn);
                    }
                    else
                    {
                        childIn = OpenFile(NullDevice, write: false);
                    }

                    childOut = OpenFile(stdoutFile ?? NullDevice, write: true);
                    childErr = OpenFile(stderrFile ?? NullDevice, write: true);

                    // posix_spawn_file_actions_t is opaque and its size differs by libc (a pointer on
                    // macOS, 80 bytes on glibc); a generous block covers both.
                    actions = Marshal.AllocHGlobal(512);
                    if (Libc.FileActionsInit(actions) != 0) throw Fail("posix_spawn_file_actions_init");
                    if (Libc.FileActionsDup2(actions, childIn, 0) != 0 ||
                        Libc.FileActionsDup2(actions, childOut, 1) != 0 ||
                        Libc.FileActionsDup2(actions, childErr, 2) != 0)
                        throw Fail("posix_spawn_file_actions_adddup2");

                    var argv = new string[args.Count + 2];
                    argv[0] = exe;
                    for (var i = 0; i < args.Count; i++) argv[i + 1] = args[i];
                    argv[argv.Length - 1] = null;

                    var error = Libc.Spawn(out var pid, exe, actions, IntPtr.Zero, argv, BuildEnvironment());
                    if (error != 0) throw new IOException("posix_spawnp(" + exe + ") failed: errno " + error);

                    PipeStream stdin = null;
                    if (pipeStdin)
                    {
                        stdin = new PipeStream(parentIn);
                        parentIn = -1;
                    }

                    return new NativeProcessPosix(pid, stdin);
                }
                finally
                {
                    if (actions != IntPtr.Zero)
                    {
                        Libc.FileActionsDestroy(actions);
                        Marshal.FreeHGlobal(actions);
                    }

                    CloseIfValid(childIn);
                    CloseIfValid(childOut);
                    CloseIfValid(childErr);
                    CloseIfValid(parentIn);
                }
            }
        }

        public override bool WaitForExit(int milliseconds)
        {
            if (_exited) return true;

            var clock = Stopwatch.StartNew();
            while (true)
            {
                var result = Libc.WaitPid(_pid, out var status, WaitNoHang);
                if (result == _pid)
                {
                    _exitCode = Decode(status);
                    _exited = true;
                    return true;
                }

                if (result < 0)
                {
                    // ECHILD: reaped elsewhere or never ours - nothing left to wait for.
                    _exitCode = -1;
                    _exited = true;
                    return true;
                }

                if (milliseconds >= 0 && clock.ElapsedMilliseconds >= milliseconds) return false;
                Thread.Sleep(10);
            }
        }

        public override void Kill()
        {
            if (_exited) return;
            Libc.Kill(_pid, SigKill);
        }

        public override void Dispose()
        {
            _stdin?.Dispose();
            _stdin = null;

            // Reap if it is already gone, so no zombie outlives the object; never block here.
            if (!_exited) WaitForExit(0);
        }

        private static int Decode(int status)
        {
            var signal = status & 0x7F;
            return signal == 0 ? (status >> 8) & 0xFF : 128 + signal;
        }

        private static int OpenFile(string path, bool write)
        {
            var flags = write ? WriteOnly | Create | Truncate : ReadOnly;
            flags |= CloseOnExecFlag;
            var fd = Libc.Open(path, flags, FileMode0644);
            if (fd < 0) throw Fail("open(" + path + ")");
            return fd;
        }

        private static void SetCloseOnExec(int fd)
        {
            if (Libc.Fcntl(fd, FSetFd, FdCloExec) != 0) throw Fail("fcntl");
        }

        private static void CloseIfValid(int fd)
        {
            if (fd >= 0) Libc.Close(fd);
        }

        private static string[] BuildEnvironment()
        {
            var variables = Environment.GetEnvironmentVariables();
            var envp = new string[variables.Count + 1];
            var i = 0;
            foreach (DictionaryEntry entry in variables) envp[i++] = entry.Key + "=" + entry.Value;
            envp[i] = null;
            return envp;
        }

        private static Exception Fail(string call) =>
            new IOException(call + " failed: errno " + Marshal.GetLastWin32Error());

        #region Constants

        private const string NullDevice = "/dev/null";
        private const int ReadOnly = 0;
        private const int WriteOnly = 1;
        private const int FileMode0644 = 420;
        private const int FSetFd = 2;
        private const int FdCloExec = 1;
        private const int WaitNoHang = 1;
        private const int SigKill = 9;
        private const int ErrnoInterrupted = 4;
        private const int ErrnoBrokenPipe = 32;

        private static int Create => IsMac ? 0x200 : 0x40;
        private static int Truncate => IsMac ? 0x400 : 0x200;
        private static int CloseOnExecFlag => IsMac ? 0x1000000 : 0x80000;

        #endregion

        /// <summary> The write end of the child's stdin. A write after the child died throws
        /// IOException (EPIPE) instead of killing the game with SIGPIPE. </summary>
        private sealed class PipeStream : Stream
        {
            private int _fd;

            public PipeStream(int fd) => _fd = fd;

            public override bool CanRead => false;
            public override bool CanSeek => false;
            public override bool CanWrite => _fd >= 0;
            public override long Length => throw new NotSupportedException();

            public override long Position
            {
                get => throw new NotSupportedException();
                set => throw new NotSupportedException();
            }

            public override void Write(byte[] buffer, int offset, int count)
            {
                if (_fd < 0) throw new ObjectDisposedException(nameof(PipeStream));

                var pin = GCHandle.Alloc(buffer, GCHandleType.Pinned);
                try
                {
                    var start = pin.AddrOfPinnedObject();
                    while (count > 0)
                    {
                        var written = Libc.Write(_fd, start + offset, (IntPtr)count).ToInt64();
                        if (written < 0)
                        {
                            var errno = Marshal.GetLastWin32Error();
                            if (errno == ErrnoInterrupted) continue;
                            if (errno == ErrnoBrokenPipe) throw new IOException("The process exited (broken pipe).");
                            throw new IOException("write failed: errno " + errno);
                        }

                        offset += (int)written;
                        count -= (int)written;
                    }
                }
                finally
                {
                    pin.Free();
                }
            }

            public override void Flush()
            {
            }

            protected override void Dispose(bool disposing)
            {
                if (_fd >= 0)
                {
                    Libc.Close(_fd);
                    _fd = -1;
                }

                base.Dispose(disposing);
            }

            public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
        }

        /// <summary> libc, under the name each platform resolves it by. </summary>
        private static class Libc
        {
            private const string Mac = "libc";
            private const string Linux = "libc.so.6";
            private const int SigPipe = 13;
            private static readonly IntPtr SigIgnore = new(1);

            public static int Pipe(int[] fds) => IsMac ? MacPipe(fds) : LinuxPipe(fds);
            public static int Open(string path, int flags, int mode) =>
                IsMac ? MacOpen(path, flags, mode) : LinuxOpen(path, flags, mode);
            public static int Close(int fd) => IsMac ? MacClose(fd) : LinuxClose(fd);
            public static int Fcntl(int fd, int cmd, int arg) => IsMac ? MacFcntl(fd, cmd, arg) : LinuxFcntl(fd, cmd, arg);
            public static IntPtr Write(int fd, IntPtr buffer, IntPtr count) =>
                IsMac ? MacWrite(fd, buffer, count) : LinuxWrite(fd, buffer, count);
            public static int WaitPid(int pid, out int status, int options) =>
                IsMac ? MacWaitPid(pid, out status, options) : LinuxWaitPid(pid, out status, options);
            public static int Kill(int pid, int signal) => IsMac ? MacKill(pid, signal) : LinuxKill(pid, signal);
            public static int FileActionsInit(IntPtr actions) =>
                IsMac ? MacFileActionsInit(actions) : LinuxFileActionsInit(actions);
            public static int FileActionsDestroy(IntPtr actions) =>
                IsMac ? MacFileActionsDestroy(actions) : LinuxFileActionsDestroy(actions);
            public static int FileActionsDup2(IntPtr actions, int fd, int target) =>
                IsMac ? MacFileActionsDup2(actions, fd, target) : LinuxFileActionsDup2(actions, fd, target);
            public static int Spawn(out int pid, string file, IntPtr actions, IntPtr attributes, string[] argv,
                string[] envp) =>
                IsMac
                    ? MacSpawn(out pid, file, actions, attributes, argv, envp)
                    : LinuxSpawn(out pid, file, actions, attributes, argv, envp);
            public static void IgnoreSigpipe()
            {
                if (IsMac) MacSignal(SigPipe, SigIgnore);
                else LinuxSignal(SigPipe, SigIgnore);
            }

            [DllImport(Mac, EntryPoint = "pipe", SetLastError = true)]
            private static extern int MacPipe(int[] fds);
            [DllImport(Linux, EntryPoint = "pipe", SetLastError = true)]
            private static extern int LinuxPipe(int[] fds);

            [DllImport(Mac, EntryPoint = "open", SetLastError = true)]
            private static extern int MacOpen([MarshalAs(UnmanagedType.LPUTF8Str)] string path, int flags, int mode);
            [DllImport(Linux, EntryPoint = "open", SetLastError = true)]
            private static extern int LinuxOpen([MarshalAs(UnmanagedType.LPUTF8Str)] string path, int flags, int mode);

            [DllImport(Mac, EntryPoint = "close", SetLastError = true)]
            private static extern int MacClose(int fd);
            [DllImport(Linux, EntryPoint = "close", SetLastError = true)]
            private static extern int LinuxClose(int fd);

            [DllImport(Mac, EntryPoint = "fcntl", SetLastError = true)]
            private static extern int MacFcntl(int fd, int cmd, int arg);
            [DllImport(Linux, EntryPoint = "fcntl", SetLastError = true)]
            private static extern int LinuxFcntl(int fd, int cmd, int arg);

            [DllImport(Mac, EntryPoint = "write", SetLastError = true)]
            private static extern IntPtr MacWrite(int fd, IntPtr buffer, IntPtr count);
            [DllImport(Linux, EntryPoint = "write", SetLastError = true)]
            private static extern IntPtr LinuxWrite(int fd, IntPtr buffer, IntPtr count);

            [DllImport(Mac, EntryPoint = "waitpid", SetLastError = true)]
            private static extern int MacWaitPid(int pid, out int status, int options);
            [DllImport(Linux, EntryPoint = "waitpid", SetLastError = true)]
            private static extern int LinuxWaitPid(int pid, out int status, int options);

            [DllImport(Mac, EntryPoint = "kill", SetLastError = true)]
            private static extern int MacKill(int pid, int signal);
            [DllImport(Linux, EntryPoint = "kill", SetLastError = true)]
            private static extern int LinuxKill(int pid, int signal);

            [DllImport(Mac, EntryPoint = "signal")]
            private static extern IntPtr MacSignal(int signal, IntPtr handler);
            [DllImport(Linux, EntryPoint = "signal")]
            private static extern IntPtr LinuxSignal(int signal, IntPtr handler);

            [DllImport(Mac, EntryPoint = "posix_spawn_file_actions_init")]
            private static extern int MacFileActionsInit(IntPtr actions);
            [DllImport(Linux, EntryPoint = "posix_spawn_file_actions_init")]
            private static extern int LinuxFileActionsInit(IntPtr actions);

            [DllImport(Mac, EntryPoint = "posix_spawn_file_actions_destroy")]
            private static extern int MacFileActionsDestroy(IntPtr actions);
            [DllImport(Linux, EntryPoint = "posix_spawn_file_actions_destroy")]
            private static extern int LinuxFileActionsDestroy(IntPtr actions);

            [DllImport(Mac, EntryPoint = "posix_spawn_file_actions_adddup2")]
            private static extern int MacFileActionsDup2(IntPtr actions, int fd, int target);
            [DllImport(Linux, EntryPoint = "posix_spawn_file_actions_adddup2")]
            private static extern int LinuxFileActionsDup2(IntPtr actions, int fd, int target);

            [DllImport(Mac, EntryPoint = "posix_spawnp")]
            private static extern int MacSpawn(out int pid, [MarshalAs(UnmanagedType.LPUTF8Str)] string file,
                IntPtr actions, IntPtr attributes,
                [MarshalAs(UnmanagedType.LPArray, ArraySubType = UnmanagedType.LPUTF8Str)] string[] argv,
                [MarshalAs(UnmanagedType.LPArray, ArraySubType = UnmanagedType.LPUTF8Str)] string[] envp);
            [DllImport(Linux, EntryPoint = "posix_spawnp")]
            private static extern int LinuxSpawn(out int pid, [MarshalAs(UnmanagedType.LPUTF8Str)] string file,
                IntPtr actions, IntPtr attributes,
                [MarshalAs(UnmanagedType.LPArray, ArraySubType = UnmanagedType.LPUTF8Str)] string[] argv,
                [MarshalAs(UnmanagedType.LPArray, ArraySubType = UnmanagedType.LPUTF8Str)] string[] envp);
        }
    }
}
