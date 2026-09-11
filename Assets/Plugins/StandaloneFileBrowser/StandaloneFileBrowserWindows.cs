#if UNITY_STANDALONE_WIN

using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace SFB
{
    // PLAIN WIN32 RATHER THAN System.Windows.Forms, and that is a build-or-not difference rather than
    // a taste one. This backend used to open Ookii.Dialogs' Vista dialogs, which are built on WinForms
    // - fine in the Editor, impossible in a player: Unity's AOT profile substitutes a ~20 KB
    // System.Windows.Forms.dll whose every member throws, so the first picker in a shipped build died
    // with `NotSupportedException: System.Windows.Forms.CommonDialog::.ctor` before showing anything.
    // Nothing here references either vendored DLL any more.
    //
    // GetOpenFileName IS NOT THE OLD DIALOG. Windows Vista and later route it to the Common Item
    // Dialog whenever no hook procedure and no dialog template are supplied, which is exactly this
    // usage - the same window Ookii opened, reached without a managed dependency that cannot be AOT
    // compiled.
    //
    // THE FOLDER PICKER IS THE SAME COMMON ITEM DIALOG, reached through IFileOpenDialog with
    // FOS_PICKFOLDERS - not SHBrowseForFolder, which is the 90s tree in a 300px box and was what
    // this backend fell back to when the WinForms dependency went. COM is called through the object's
    // own vtable rather than through [ComImport] interfaces, so nothing here needs the runtime's COM
    // support to survive IL2CPP: the calls are ordinary function pointers, exactly like the DllImports
    // beside them. SHBrowseForFolder stays as the fallback for a machine where the dialog cannot be
    // created at all.
    //
    // EVERY STRING CROSSES AS AN EXPLICIT IntPtr. OPENFILENAME's filter is a run of null-separated
    // segments closed by a second null, which no `CharSet.Unicode` string field can carry, and mixing
    // marshalled fields with hand-allocated ones in the same struct is how the layout stops matching.
    // One rule for all of them keeps the struct blittable and the frees in one `finally`.

    public class StandaloneFileBrowserWindows : IStandaloneFileBrowser
    {
        private const int OfnReadOnly = 0x00000001;
        private const int OfnOverwritePrompt = 0x00000002;
        private const int OfnNoChangeDir = 0x00000008;
        private const int OfnAllowMultiselect = 0x00000200;
        private const int OfnPathMustExist = 0x00000800;
        private const int OfnFileMustExist = 0x00001000;
        private const int OfnExplorer = 0x00080000;

        private const uint BifReturnOnlyFsDirs = 0x00000001;
        private const uint BifEditBox = 0x00000010;
        private const uint BifNewDialogStyle = 0x00000040;

        private const uint FosNoChangeDir = 0x00000008;
        private const uint FosPickFolders = 0x00000020;
        private const uint FosForceFilesystem = 0x00000040;
        private const uint FosPathMustExist = 0x00000800;

        /// <summary> SIGDN_FILESYSPATH - the one display form that is a path on disk. </summary>
        private const uint SigdnFileSysPath = 0x80058000;

        private const uint ClsCtxInprocServer = 0x00000001;
        private const int HResultOk = 0;

        // What Show() answers when the player closed the dialog without choosing: an outcome, not a
        // failure, so it must not fall back to the old browser.
        private const int HResultCancelled = unchecked((int)0x800704C7);

        // Vtable slots, counted from the interface's own declaration order with IUnknown's three at
        // the front. IFileOpenDialog derives from IFileDialog, which derives from IModalWindow, so
        // Show is slot 3 and IFileDialog's own methods follow it in header order. These numbers are
        // an ABI and cannot drift - a released interface never reorders - but they are also the one
        // thing here a typo makes catastrophic rather than wrong, so each is named.
        private const int SlotRelease = 2;
        private const int SlotShow = 3;
        private const int SlotSetOptions = 9;
        private const int SlotGetOptions = 10;
        private const int SlotSetFolder = 12;
        private const int SlotSetTitle = 17;
        private const int SlotGetResult = 20;

        /// <summary> IShellItem::GetDisplayName - IUnknown's three, then BindToHandler and GetParent.
        /// </summary>
        private const int SlotGetDisplayName = 5;

        private static readonly Guid ClsidFileOpenDialog = new("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7");
        private static readonly Guid IidFileOpenDialog = new("D57C7288-D4AD-4768-BE02-9D969532D960");
        private static readonly Guid IidShellItem = new("43826D1E-E718-42EE-BC55-A1E261C37BFE");

        // Room for a multiselect answer: the directory plus every file name, all in one buffer.
        private const int PathBufferChars = 32 * 1024;

        [StructLayout(LayoutKind.Sequential)]
        private struct OpenFileName
        {
            public int structSize;
            public IntPtr hwndOwner;
            public IntPtr hInstance;
            public IntPtr filter;
            public IntPtr customFilter;
            public int maxCustFilter;
            public int filterIndex;
            public IntPtr file;
            public int maxFile;
            public IntPtr fileTitle;
            public int maxFileTitle;
            public IntPtr initialDir;
            public IntPtr title;
            public int flags;
            public short fileOffset;
            public short fileExtension;
            public IntPtr defExt;
            public IntPtr custData;
            public IntPtr hook;
            public IntPtr templateName;
            public IntPtr reserved;
            public int reservedDword;
            public int flagsEx;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BrowseInfo
        {
            public IntPtr hwndOwner;
            public IntPtr pidlRoot;
            public IntPtr displayName;
            public IntPtr title;
            public uint flags;
            public IntPtr callback;
            public IntPtr lParam;
            public int image;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetActiveWindow();

        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetOpenFileNameW")]
        private static extern bool GetOpenFileName(ref OpenFileName args);

        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetSaveFileNameW")]
        private static extern bool GetSaveFileName(ref OpenFileName args);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHBrowseForFolderW")]
        private static extern IntPtr SHBrowseForFolder(ref BrowseInfo args);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHGetPathFromIDListEx")]
        private static extern bool SHGetPathFromIDListEx(IntPtr pidl, IntPtr path, int pathChars, int options);

        [DllImport("ole32.dll")]
        private static extern void CoTaskMemFree(IntPtr pointer);

        // BIF_NEWDIALOGSTYLE is the difference between the resizable folder browser and the 2000-era
        // tree, and it is documented as requiring an OLE-initialized thread. Best effort by design:
        // a thread already living in the multithreaded apartment answers RPC_E_CHANGED_MODE and
        // changes nothing, which costs the new style and nothing else.
        [DllImport("ole32.dll")]
        private static extern int OleInitialize(IntPtr reserved);

        [DllImport("ole32.dll")]
        private static extern int CoCreateInstance(ref Guid clsid, IntPtr outer, uint context, ref Guid iid,
            out IntPtr instance);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHCreateItemFromParsingName([MarshalAs(UnmanagedType.LPWStr)] string path,
            IntPtr bindContext, ref Guid iid, out IntPtr item);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate uint ReleaseFn(IntPtr self);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int ShowFn(IntPtr self, IntPtr owner);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int GetOptionsFn(IntPtr self, out uint options);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int SetOptionsFn(IntPtr self, uint options);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int SetTitleFn(IntPtr self, [MarshalAs(UnmanagedType.LPWStr)] string title);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int SetFolderFn(IntPtr self, IntPtr item);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int GetResultFn(IntPtr self, out IntPtr item);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int GetDisplayNameFn(IntPtr self, uint form, out IntPtr name);

        public string[] OpenFilePanel(string title, string directory, ExtensionFilter[] extensions, bool multiselect)
        {
            var flags = OfnExplorer | OfnFileMustExist | OfnPathMustExist | OfnNoChangeDir | OfnReadOnly;
            if (multiselect)
            {
                flags |= OfnAllowMultiselect;
            }

            var file = Marshal.AllocHGlobal(PathBufferChars * 2);
            var args = new OpenFileName();
            try
            {
                ZeroBuffer(file, PathBufferChars);
                Fill(ref args, title, directory, extensions, flags, file);

                if (!GetOpenFileName(ref args))
                {
                    return new string[0];
                }

                return ReadFileNames(file);
            }
            finally
            {
                Free(ref args);
                Marshal.FreeHGlobal(file);
            }
        }

        public void OpenFilePanelAsync(string title, string directory, ExtensionFilter[] extensions, bool multiselect,
            Action<string[]> cb)
        {
            cb.Invoke(OpenFilePanel(title, directory, extensions, multiselect));
        }

        // The folder browser picks ONE folder whatever `multiselect` says - every caller in this
        // project asks for exactly that, and IFileOpenDialog's own multiselect is a file feature.
        public string[] OpenFolderPanel(string title, string directory, bool multiselect)
        {
            OleInitialize(IntPtr.Zero);

            if (TryPickFolder(title, directory, out var picked))
            {
                return string.IsNullOrEmpty(picked) ? new string[0] : new[] { picked };
            }

            return PickFolderLegacy(title);
        }

        // TRUE MEANS THE DIALOG ANSWERED, not that a folder came back - a cancelled dialog answers
        // with an empty path and must NOT drop to the old browser, which would reopen the question
        // the player just closed. False is reserved for a dialog that could not be created or shown
        // at all, which is the only case the fallback is for.
        private static bool TryPickFolder(string title, string directory, out string path)
        {
            path = string.Empty;

            var clsid = ClsidFileOpenDialog;
            var iid = IidFileOpenDialog;
            if (CoCreateInstance(ref clsid, IntPtr.Zero, ClsCtxInprocServer, ref iid, out var dialog) != HResultOk ||
                dialog == IntPtr.Zero)
            {
                return false;
            }

            try
            {
                // The options are READ and added to rather than written outright: the dialog carries
                // defaults of its own, and replacing them is how a picker loses behaviour nobody
                // asked it to change.
                if (Bind<GetOptionsFn>(dialog, SlotGetOptions)(dialog, out var options) != HResultOk)
                {
                    return false;
                }

                options |= FosPickFolders | FosForceFilesystem | FosPathMustExist | FosNoChangeDir;
                if (Bind<SetOptionsFn>(dialog, SlotSetOptions)(dialog, options) != HResultOk)
                {
                    return false;
                }

                if (!string.IsNullOrEmpty(title))
                {
                    Bind<SetTitleFn>(dialog, SlotSetTitle)(dialog, title);
                }

                SetStartFolder(dialog, directory);

                var shown = Bind<ShowFn>(dialog, SlotShow)(dialog, GetActiveWindow());
                if (shown == HResultCancelled)
                {
                    return true;
                }

                if (shown != HResultOk)
                {
                    return false;
                }

                if (Bind<GetResultFn>(dialog, SlotGetResult)(dialog, out var item) != HResultOk ||
                    item == IntPtr.Zero)
                {
                    return false;
                }

                try
                {
                    path = ReadFileSystemPath(item);
                }
                finally
                {
                    Release(item);
                }

                return true;
            }
            finally
            {
                Release(dialog);
            }
        }

        // Best effort, exactly like the title: a starting folder that no longer exists is a stored
        // path gone stale, and refusing to open the picker over it would be worse than opening it
        // wherever Windows would have.
        private static void SetStartFolder(IntPtr dialog, string directory)
        {
            if (string.IsNullOrEmpty(directory))
            {
                return;
            }

            var iid = IidShellItem;
            if (SHCreateItemFromParsingName(directory, IntPtr.Zero, ref iid, out var item) != HResultOk ||
                item == IntPtr.Zero)
            {
                return;
            }

            try
            {
                Bind<SetFolderFn>(dialog, SlotSetFolder)(dialog, item);
            }
            finally
            {
                Release(item);
            }
        }

        // FOS_FORCEFILESYSTEM already refused anything that is not on disk, so this asks for the one
        // display form that is a path and treats anything else as nothing chosen.
        private static string ReadFileSystemPath(IntPtr shellItem)
        {
            if (Bind<GetDisplayNameFn>(shellItem, SlotGetDisplayName)(shellItem, SigdnFileSysPath, out var native) !=
                HResultOk || native == IntPtr.Zero)
            {
                return string.Empty;
            }

            try
            {
                return Marshal.PtrToStringUni(native) ?? string.Empty;
            }
            finally
            {
                CoTaskMemFree(native);
            }
        }

        // A COM object's first field is its vtable, and the vtable is an array of function pointers -
        // so calling one is reading two pointers and marshalling the second as a delegate. Doing it
        // by hand rather than through [ComImport] keeps the whole path inside plain P/Invoke, which
        // is what the header's IL2CPP note is about.
        private static T Bind<T>(IntPtr instance, int slot) where T : Delegate
        {
            var vtable = Marshal.ReadIntPtr(instance);
            var method = Marshal.ReadIntPtr(vtable, slot * IntPtr.Size);
            return Marshal.GetDelegateForFunctionPointer<T>(method);
        }

        private static void Release(IntPtr instance)
        {
            if (instance == IntPtr.Zero)
            {
                return;
            }

            Bind<ReleaseFn>(instance, SlotRelease)(instance);
        }

        // THE 90s TREE, KEPT ONLY AS A FALLBACK. It honours neither a starting directory nor a
        // window title beyond the instruction line, since SHBrowseForFolder takes them as replies
        // from a BFFM_INITIALIZED callback rather than as arguments - which is part of why it is no
        // longer what a player sees.
        private static string[] PickFolderLegacy(string title)
        {
            var args = new BrowseInfo
            {
                hwndOwner = GetActiveWindow(),
                pidlRoot = IntPtr.Zero,
                displayName = IntPtr.Zero,
                title = ToNative(title),
                flags = BifReturnOnlyFsDirs | BifNewDialogStyle | BifEditBox,
                callback = IntPtr.Zero,
                lParam = IntPtr.Zero,
                image = 0,
            };

            var idList = IntPtr.Zero;
            var path = Marshal.AllocHGlobal(PathBufferChars * 2);
            try
            {
                ZeroBuffer(path, PathBufferChars);

                idList = SHBrowseForFolder(ref args);
                if (idList == IntPtr.Zero)
                {
                    return new string[0];
                }

                if (!SHGetPathFromIDListEx(idList, path, PathBufferChars, 0))
                {
                    return new string[0];
                }

                var selected = Marshal.PtrToStringUni(path);
                return string.IsNullOrEmpty(selected) ? new string[0] : new[] { selected };
            }
            finally
            {
                if (idList != IntPtr.Zero)
                {
                    CoTaskMemFree(idList);
                }

                Marshal.FreeHGlobal(path);
                FreeIfSet(ref args.title);
            }
        }

        public void OpenFolderPanelAsync(string title, string directory, bool multiselect, Action<string[]> cb)
        {
            cb.Invoke(OpenFolderPanel(title, directory, multiselect));
        }

        public string SaveFilePanel(string title, string directory, string defaultName, ExtensionFilter[] extensions)
        {
            var flags = OfnExplorer | OfnOverwritePrompt | OfnPathMustExist | OfnNoChangeDir;

            var file = Marshal.AllocHGlobal(PathBufferChars * 2);
            var args = new OpenFileName();
            try
            {
                ZeroBuffer(file, PathBufferChars);
                if (!string.IsNullOrEmpty(defaultName))
                {
                    WriteBuffer(file, defaultName, PathBufferChars);
                }

                Fill(ref args, title, directory, extensions, flags, file);

                // The extension the dialog appends when the author types a bare name. Only the first
                // filter's first extension can answer that, which is what AddExtension did before.
                if (extensions != null && extensions.Length > 0 && extensions[0].Extensions.Length > 0)
                {
                    args.defExt = ToNative(extensions[0].Extensions[0]);
                }

                if (!GetSaveFileName(ref args))
                {
                    return string.Empty;
                }

                return Marshal.PtrToStringUni(file) ?? string.Empty;
            }
            finally
            {
                Free(ref args);
                Marshal.FreeHGlobal(file);
            }
        }

        public void SaveFilePanelAsync(string title, string directory, string defaultName, ExtensionFilter[] extensions,
            Action<string> cb)
        {
            cb.Invoke(SaveFilePanel(title, directory, defaultName, extensions));
        }

        private static void Fill(ref OpenFileName args, string title, string directory,
            ExtensionFilter[] extensions, int flags, IntPtr file)
        {
            args.structSize = Marshal.SizeOf(typeof(OpenFileName));
            args.hwndOwner = GetActiveWindow();
            args.filter = GetFilterFromFileExtensionList(extensions);
            args.filterIndex = 1;
            args.file = file;
            args.maxFile = PathBufferChars;
            args.initialDir = string.IsNullOrEmpty(directory) ? IntPtr.Zero : ToNative(GetDirectoryPath(directory));
            args.title = ToNative(title);
            args.flags = flags;
        }

        private static void Free(ref OpenFileName args)
        {
            FreeIfSet(ref args.filter);
            FreeIfSet(ref args.initialDir);
            FreeIfSet(ref args.title);
            FreeIfSet(ref args.defExt);
        }

        private static void FreeIfSet(ref IntPtr pointer)
        {
            if (pointer == IntPtr.Zero)
            {
                return;
            }

            Marshal.FreeHGlobal(pointer);
            pointer = IntPtr.Zero;
        }

        private static IntPtr ToNative(string value)
        {
            return string.IsNullOrEmpty(value) ? IntPtr.Zero : Marshal.StringToHGlobalUni(value);
        }

        private static void ZeroBuffer(IntPtr buffer, int chars)
        {
            for (var i = 0; i < chars; i++)
            {
                Marshal.WriteInt16(buffer, i * 2, 0);
            }
        }

        private static void WriteBuffer(IntPtr buffer, string value, int capacityChars)
        {
            var length = Math.Min(value.Length, capacityChars - 1);
            for (var i = 0; i < length; i++)
            {
                Marshal.WriteInt16(buffer, i * 2, value[i]);
            }

            Marshal.WriteInt16(buffer, length * 2, 0);
        }

        // A MULTISELECT ANSWER IS A LIST, NOT A STRING. One file comes back as a full path and
        // nothing else; two or more come back as the directory followed by bare names, every entry
        // null-terminated and the run closed by an empty one - so the count is what decides how to
        // read what is in the buffer, and it cannot be known before reading it.
        private static string[] ReadFileNames(IntPtr buffer)
        {
            var entries = new List<string>();

            var offset = 0;
            while (offset < PathBufferChars)
            {
                var entry = Marshal.PtrToStringUni(IntPtr.Add(buffer, offset * 2));
                if (string.IsNullOrEmpty(entry))
                {
                    break;
                }

                entries.Add(entry);
                offset += entry.Length + 1;
            }

            if (entries.Count <= 1)
            {
                return entries.ToArray();
            }

            var directory = entries[0];
            var paths = new string[entries.Count - 1];
            for (var i = 1; i < entries.Count; i++)
            {
                paths[i - 1] = Path.Combine(directory, entries[i]);
            }

            return paths;
        }

        // OPENFILENAME filter format: a description and a `;`-separated pattern list per entry, every
        // segment null-terminated, the whole run closed by one more null - which is what the trailing
        // '\0' here plus StringToHGlobalUni's own terminator make. An entry with no name of its own
        // is described by its patterns, since an empty description draws an empty combo box row.
        private static IntPtr GetFilterFromFileExtensionList(ExtensionFilter[] extensions)
        {
            if (extensions == null || extensions.Length == 0)
            {
                return IntPtr.Zero;
            }

            var builder = new StringBuilder();
            foreach (var filter in extensions)
            {
                var patterns = new StringBuilder();
                foreach (var extension in filter.Extensions)
                {
                    if (patterns.Length > 0)
                    {
                        patterns.Append(';');
                    }

                    patterns.Append(extension == "*" ? "*.*" : "*." + extension);
                }

                if (patterns.Length == 0)
                {
                    continue;
                }

                builder.Append(string.IsNullOrEmpty(filter.Name) ? patterns.ToString() : filter.Name);
                builder.Append('\0');
                builder.Append(patterns);
                builder.Append('\0');
            }

            return builder.Length == 0 ? IntPtr.Zero : Marshal.StringToHGlobalUni(builder.Append('\0').ToString());
        }

        private static string GetDirectoryPath(string directory)
        {
            var directoryPath = Path.GetFullPath(directory);
            if (!directoryPath.EndsWith("\\"))
            {
                directoryPath += "\\";
            }

            if (Path.GetPathRoot(directoryPath) == directoryPath)
            {
                return directory;
            }

            return Path.GetDirectoryName(directoryPath) + Path.DirectorySeparatorChar;
        }
    }
}

#endif