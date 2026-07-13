using System.IO;
using BH.Shared.Logging;
using SFB;

namespace BH.Services.GameEditor.Services
{
    /// <summary>
    /// OS-level file system access: native "open file" dialog via the vendored Unity Standalone
    /// File Browser plugin (Assets/Plugins/StandaloneFileBrowser), plus revealing a folder in the
    /// OS file explorer — Windows/Mac/Linux (and the Editor) only. StandaloneFileBrowser's own
    /// static constructor never assigns a platform wrapper on Android/iOS/WebGL, so calling it
    /// there would NullReferenceException; IsSupported reflects exactly that, and every method
    /// checks it first. Mobile/WebGL builds get nothing from this — no picker, no folder reveal.
    /// </summary>
    public class FileSystemService
    {
        public bool IsSupported
        {
            get
            {
#if UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX || UNITY_STANDALONE_LINUX || UNITY_EDITOR
                return true;
#else
                return false;
#endif
            }
        }

        /// <param name="title">Dialog title</param>
        /// <param name="extensionsCsv">Comma-separated extensions without dots, e.g. "png,jpg,jpeg"</param>
        /// <returns>The chosen absolute path, or null if unsupported/cancelled.</returns>
        public string OpenFile(string title, string extensionsCsv)
        {
            if (!IsSupported)
            {
                BHLogger.LogWarning<FileSystemService>("No native file picker on this platform (Windows/Mac/Linux only) — paste a path/URL instead.");
                return null;
            }

            var extensions = new[] { new ExtensionFilter(string.Empty, extensionsCsv.Split(',')) };
            var paths = StandaloneFileBrowser.OpenFilePanel(title, string.Empty, extensions, false);
            return paths.Length > 0 ? paths[0] : null;
        }

        /// <summary> Reveals a folder in the OS file explorer (Explorer/Finder/xdg-open). </summary>
        public void OpenFolder(string path)
        {
            if (!IsSupported)
            {
                BHLogger.LogWarning<FileSystemService>("No native folder access on this platform (Windows/Mac/Linux only).");
                return;
            }
            if (string.IsNullOrEmpty(path) || !Directory.Exists(path))
            {
                BHLogger.LogWarning<FileSystemService>($"Can't open folder, doesn't exist: {path}");
                return;
            }

#if UNITY_EDITOR
            UnityEditor.EditorUtility.RevealInFinder(path);
#elif UNITY_STANDALONE_WIN
            System.Diagnostics.Process.Start("explorer.exe", $"\"{path}\"");
#elif UNITY_STANDALONE_OSX
            System.Diagnostics.Process.Start("open", $"\"{path}\"");
#elif UNITY_STANDALONE_LINUX
            System.Diagnostics.Process.Start("xdg-open", $"\"{path}\"");
#endif
        }
    }
}
