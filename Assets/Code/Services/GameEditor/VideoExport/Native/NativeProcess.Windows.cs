using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace BH.Services.GameEditor.VideoExport.Native
{
    // THE CHILD INHERITS EXACTLY ITS THREE HANDLES, through PROC_THREAD_ATTRIBUTE_HANDLE_LIST. Plain
    // bInheritHandles hands it EVERY inheritable handle this process owns, and the Unity Editor owns
    // plenty. The pipe is created NON-inheritable and only its READ end is switched on afterwards: the
    // write end is never inheritable for even an instant, so no process this one starts - ours or
    // Unity's own, on any thread - can hold a copy of it. A copy is what keeps the child's stdin open,
    // and ffmpeg would wait forever for an end of input.
    //
    // STDIN IS WRITTEN THROUGH WriteFile, NOT A FileStream. Measured under Unity's Mono (2026-10-02,
    // the Editor's MonoBleedingEdge): disposing `new FileStream(new SafeFileHandle(pipe, true), ...)`
    // left the pipe open - the child never saw end of input - while the identical code under .NET 8
    // closed it. PipeWriter owns the handle and CloseHandle()s it itself, so no runtime's FileStream
    // has a say in when the child's input ends.

    /// <summary> <see cref="NativeProcess"/> over kernel32: CreatePipe, CreateFileW, CreateProcessW. </summary>
    internal sealed class NativeProcessWindows : NativeProcess
    {
        private IntPtr _process;
        private PipeWriter _stdin;
        private int _exitCode;
        private bool _exited;

        private NativeProcessWindows(IntPtr process, PipeWriter stdin)
        {
            _process = process;
            _stdin = stdin;
        }

        public override Stream StandardInput => _stdin;

        public override int ExitCode => _exitCode;

        public static NativeProcess Spawn(string exe, IReadOnlyList<string> args, bool pipeStdin,
            string stdoutFile, string stderrFile)
        {
            var notInheritable = new SecurityAttributes
            {
                Length = Marshal.SizeOf<SecurityAttributes>(),
                SecurityDescriptor = IntPtr.Zero,
                InheritHandle = false,
            };
            var inheritable = notInheritable;
            inheritable.InheritHandle = true;

            var childIn = InvalidHandle;
            var parentIn = InvalidHandle;
            var childOut = InvalidHandle;
            var childErr = InvalidHandle;
            var handles = IntPtr.Zero;
            var attributes = IntPtr.Zero;
            try
            {
                if (pipeStdin)
                {
                    if (!CreatePipe(out childIn, out parentIn, ref notInheritable, 0)) throw Fail("CreatePipe");
                    if (!SetHandleInformation(childIn, HandleFlagInherit, HandleFlagInherit))
                        throw Fail("SetHandleInformation");
                }
                else
                {
                    childIn = OpenFile(NullDevice, GenericRead, OpenExisting, ref inheritable);
                }

                childOut = OpenFile(stdoutFile ?? NullDevice, GenericWrite, CreateAlways, ref inheritable);
                childErr = OpenFile(stderrFile ?? NullDevice, GenericWrite, CreateAlways, ref inheritable);

                // The list must stay alive until CreateProcessW returns, so it is unmanaged memory.
                handles = Marshal.AllocHGlobal(IntPtr.Size * 3);
                Marshal.WriteIntPtr(handles, 0, childIn);
                Marshal.WriteIntPtr(handles, IntPtr.Size, childOut);
                Marshal.WriteIntPtr(handles, IntPtr.Size * 2, childErr);
                attributes = CreateHandleListAttribute(handles, 3);

                var startup = new StartupInfoEx
                {
                    StartupInfo = new StartupInfo
                    {
                        Size = Marshal.SizeOf<StartupInfoEx>(),
                        Flags = StartfUseStdHandles,
                        StdInput = childIn,
                        StdOutput = childOut,
                        StdError = childErr,
                    },
                    AttributeList = attributes,
                };

                // CreateProcessW may write into the command line buffer, so it must be mutable.
                var commandLine = new StringBuilder(BuildWindowsCommandLine(exe, args));
                if (!CreateProcessW(null, commandLine, IntPtr.Zero, IntPtr.Zero, true,
                        CreateNoWindow | ExtendedStartupInfoPresent, IntPtr.Zero, null, ref startup, out var info))
                    throw Fail("CreateProcessW(" + exe + ")");

                CloseHandle(info.Thread);

                PipeWriter stdin = null;
                if (pipeStdin)
                {
                    stdin = new PipeWriter(parentIn);
                    parentIn = InvalidHandle;
                }

                return new NativeProcessWindows(info.Process, stdin);
            }
            finally
            {
                if (attributes != IntPtr.Zero)
                {
                    DeleteProcThreadAttributeList(attributes);
                    Marshal.FreeHGlobal(attributes);
                }

                if (handles != IntPtr.Zero) Marshal.FreeHGlobal(handles);

                // The child holds its own copies now; ours would keep its stdin open forever.
                CloseIfValid(childIn);
                CloseIfValid(childOut);
                CloseIfValid(childErr);
                CloseIfValid(parentIn);
            }
        }

        public override bool WaitForExit(int milliseconds)
        {
            if (_exited) return true;
            if (_process == IntPtr.Zero) return true;

            var timeout = milliseconds < 0 ? Infinite : (uint)milliseconds;
            var result = WaitForSingleObject(_process, timeout);
            if (result != WaitObject0) return false;

            _exitCode = GetExitCodeProcess(_process, out var code) ? unchecked((int)code) : -1;
            _exited = true;
            return true;
        }

        public override void Kill()
        {
            if (_exited || _process == IntPtr.Zero) return;
            TerminateProcess(_process, 1);
        }

        public override void Dispose()
        {
            _stdin?.Dispose();
            _stdin = null;
            if (_process != IntPtr.Zero)
            {
                CloseHandle(_process);
                _process = IntPtr.Zero;
            }
        }

        private static IntPtr CreateHandleListAttribute(IntPtr handles, int count)
        {
            var size = IntPtr.Zero;
            InitializeProcThreadAttributeList(IntPtr.Zero, 1, 0, ref size);
            var list = Marshal.AllocHGlobal(size);
            if (!InitializeProcThreadAttributeList(list, 1, 0, ref size))
            {
                var failure = Fail("InitializeProcThreadAttributeList");
                Marshal.FreeHGlobal(list);
                throw failure;
            }

            if (!UpdateProcThreadAttribute(list, 0, ProcThreadAttributeHandleList, handles,
                    (IntPtr)(IntPtr.Size * count), IntPtr.Zero, IntPtr.Zero))
            {
                var failure = Fail("UpdateProcThreadAttribute");
                DeleteProcThreadAttributeList(list);
                Marshal.FreeHGlobal(list);
                throw failure;
            }

            return list;
        }

        private static IntPtr OpenFile(string path, uint access, uint disposition, ref SecurityAttributes security)
        {
            var handle = CreateFileW(path, access, FileShareAll, ref security, disposition, FileAttributeNormal,
                IntPtr.Zero);
            if (handle == InvalidHandle) throw Fail("CreateFileW(" + path + ")");
            return handle;
        }

        private static void CloseIfValid(IntPtr handle)
        {
            if (handle != InvalidHandle && handle != IntPtr.Zero) CloseHandle(handle);
        }

        private static Exception Fail(string call)
        {
            var error = Marshal.GetLastWin32Error();
            return new IOException(call + " failed: " + new Win32Exception(error).Message + " (" + error + ")");
        }

        /// <summary> The write end of the child's stdin. Disposing it CloseHandle()s the pipe, which is
        /// the child's end of input; a write after the child died throws IOException. </summary>
        private sealed class PipeWriter : Stream
        {
            private IntPtr _handle;

            public PipeWriter(IntPtr handle) => _handle = handle;

            public override bool CanRead => false;
            public override bool CanSeek => false;
            public override bool CanWrite => _handle != IntPtr.Zero;
            public override long Length => throw new NotSupportedException();

            public override long Position
            {
                get => throw new NotSupportedException();
                set => throw new NotSupportedException();
            }

            public override void Write(byte[] buffer, int offset, int count)
            {
                if (_handle == IntPtr.Zero) throw new ObjectDisposedException(nameof(PipeWriter));

                var pin = GCHandle.Alloc(buffer, GCHandleType.Pinned);
                try
                {
                    var start = pin.AddrOfPinnedObject();
                    while (count > 0)
                    {
                        if (!WriteFile(_handle, start + offset, count, out var written, IntPtr.Zero))
                        {
                            var error = Marshal.GetLastWin32Error();
                            if (error == ErrorBrokenPipe || error == ErrorNoData)
                                throw new IOException("The process exited (broken pipe).");
                            throw new IOException("WriteFile failed: " + new Win32Exception(error).Message +
                                                  " (" + error + ")");
                        }

                        offset += written;
                        count -= written;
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
                if (_handle != IntPtr.Zero)
                {
                    CloseHandle(_handle);
                    _handle = IntPtr.Zero;
                }

                base.Dispose(disposing);
            }

            public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
        }

        #region kernel32

        private const string NullDevice = "NUL";
        private const uint GenericRead = 0x80000000;
        private const uint GenericWrite = 0x40000000;
        private const uint FileShareAll = 0x7;
        private const uint CreateAlways = 2;
        private const uint OpenExisting = 3;
        private const uint FileAttributeNormal = 0x80;
        private const uint HandleFlagInherit = 0x1;
        private const int StartfUseStdHandles = 0x100;
        private const uint CreateNoWindow = 0x08000000;
        private const uint ExtendedStartupInfoPresent = 0x00080000;
        private const uint Infinite = 0xFFFFFFFF;
        private const uint WaitObject0 = 0;
        private const int ErrorBrokenPipe = 109;
        private const int ErrorNoData = 232;
        private static readonly IntPtr ProcThreadAttributeHandleList = new(0x00020002);
        private static readonly IntPtr InvalidHandle = new(-1);

        [StructLayout(LayoutKind.Sequential)]
        private struct SecurityAttributes
        {
            public int Length;
            public IntPtr SecurityDescriptor;
            [MarshalAs(UnmanagedType.Bool)] public bool InheritHandle;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct StartupInfo
        {
            public int Size;
            public IntPtr Reserved;
            public IntPtr Desktop;
            public IntPtr Title;
            public int X;
            public int Y;
            public int XSize;
            public int YSize;
            public int XCountChars;
            public int YCountChars;
            public int FillAttribute;
            public int Flags;
            public short ShowWindow;
            public short Reserved2Size;
            public IntPtr Reserved2;
            public IntPtr StdInput;
            public IntPtr StdOutput;
            public IntPtr StdError;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct StartupInfoEx
        {
            public StartupInfo StartupInfo;
            public IntPtr AttributeList;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ProcessInformation
        {
            public IntPtr Process;
            public IntPtr Thread;
            public int ProcessId;
            public int ThreadId;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CreatePipe(out IntPtr readPipe, out IntPtr writePipe,
            ref SecurityAttributes attributes, uint size);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetHandleInformation(IntPtr handle, uint mask, uint flags);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateFileW(string fileName, uint access, uint share,
            ref SecurityAttributes security, uint disposition, uint flags, IntPtr template);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool InitializeProcThreadAttributeList(IntPtr list, int count, int flags,
            ref IntPtr size);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UpdateProcThreadAttribute(IntPtr list, uint flags, IntPtr attribute,
            IntPtr value, IntPtr size, IntPtr previousValue, IntPtr returnSize);

        [DllImport("kernel32.dll")]
        private static extern void DeleteProcThreadAttributeList(IntPtr list);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CreateProcessW(string applicationName, StringBuilder commandLine,
            IntPtr processAttributes, IntPtr threadAttributes, [MarshalAs(UnmanagedType.Bool)] bool inheritHandles,
            uint creationFlags, IntPtr environment, string currentDirectory, ref StartupInfoEx startupInfo,
            out ProcessInformation processInformation);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool WriteFile(IntPtr file, IntPtr buffer, int count, out int written,
            IntPtr overlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetExitCodeProcess(IntPtr process, out uint exitCode);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool TerminateProcess(IntPtr process, uint exitCode);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CloseHandle(IntPtr handle);

        #endregion
    }
}