using BH.Core.Utils;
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
                BHLogger.LogWarning<FileSystemService>(
                    "No native file picker on this platform (Windows/Mac/Linux only) — paste a path/URL instead.");
                return null;
            }

            var extensions = new[] { new ExtensionFilter(string.Empty, extensionsCsv.Split(',')) };
            var paths = StandaloneFileBrowser.OpenFilePanel(title, string.Empty, extensions, false);
            return paths.Length > 0 ? paths[0] : null;
        }

        /// <param name="title">Dialog title</param>
        /// <returns>The chosen absolute folder path, or null if unsupported/cancelled.</returns>
        public string PickFolder(string title)
        {
            if (!IsSupported)
            {
                BHLogger.LogWarning<FileSystemService>(
                    "No native folder picker on this platform (Windows/Mac/Linux only).");
                return null;
            }

            var paths = StandaloneFileBrowser.OpenFolderPanel(title, string.Empty, false);
            return paths.Length > 0 ? paths[0] : null;
        }

        // The only picker here that names a file that does not exist yet, which is why it takes a
        // default name: an export offers one rather than making the author invent it, and the OS
        // dialog is where they overrule it. The extension is handed over WITHOUT its dot, like
        // OpenFile's, since that is what the plugin's filter type takes.

        /// <param name="title">Dialog title</param>
        /// <param name="defaultName">File name offered in the dialog, without an extension</param>
        /// <param name="extensionWithoutDot">e.g. "gz" - a compound one is not a filter, see below</param>
        /// <returns>The chosen absolute path, or null if unsupported/cancelled.</returns>
        public string SaveFile(string title, string defaultName, string extensionWithoutDot)
        {
            if (!IsSupported)
            {
                BHLogger.LogWarning<FileSystemService>(
                    "No native save dialog on this platform (Windows/Mac/Linux only).");
                return null;
            }

            var path = StandaloneFileBrowser.SaveFilePanel(title, string.Empty, defaultName, extensionWithoutDot);
            return string.IsNullOrEmpty(path) ? null : path;
        }

        /// <summary> Reveals a folder in the OS file explorer (Explorer/Finder/xdg-open). </summary>
        public void OpenFolder(string path) => PathUtils.OpenFolder(path);
    }
}