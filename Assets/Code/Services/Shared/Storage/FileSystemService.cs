using BH.Core.Utils;
using BH.Services.Shared.ViewsUnmanaged;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using SFB;
using UnityEngine;

namespace BH.Services.Shared.Storage
{
    // Two backends: the vendored Standalone File Browser (desktop, Editor) and `NativeStorageProvider` (SAF).
    // `CanUseRawPaths` decides what a FEATURE does: false means stage a copy or refuse, never `System.IO`
    // a picked location. Pickers are async because SAF answers frames later. Why: ANDROID_STORAGE.md

    /// <summary> OS-level file system access: native pickers, and revealing a folder in the OS file
    /// browser. </summary>
    public class FileSystemService
    {
        // Consent is shown ONCE per install, before the first system picker, and gates the PICKERS ONLY (the
        // `Can*` flags stay true). In `PlayerPrefs`, not `UserSettings`: no model bump for a bool the system
        // can answer. Why: Docs/Architecture/ANDROID_STORAGE.md
        private const string ConsentShownKey = "bh.storage.consent-shown";

        private readonly StorageConsentView _consent;

        public FileSystemService(StorageConsentView consent) => _consent = consent;

        private static bool HasStandaloneBrowser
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

        private static bool HasNativeStorage => NativeStorageProvider.IsAvailable;

        /// <summary> Whether an "open file" dialog can be shown. </summary>
        public bool CanPickFile => HasStandaloneBrowser || HasNativeStorage;

        /// <summary> Whether an "open folder" dialog can be shown. </summary>
        public bool CanPickFolder => HasStandaloneBrowser || HasNativeStorage;

        /// <summary> Whether a "save as" dialog can be shown. </summary>
        public bool CanSaveFile => HasStandaloneBrowser || HasNativeStorage;

        /// <summary> Whether a folder can be revealed in the OS file browser. There is no Storage
        /// Access Framework equivalent of "show me this folder", so this is desktop-only. </summary>
        public bool CanRevealFolder => HasStandaloneBrowser;

        /// <summary> Whether what a picker returns is a path the <c>System.IO</c> APIs can open.
        /// False on Android, where it is a document uri - ask this before handing a picked location
        /// to anything that takes a path. </summary>
        public bool CanUseRawPaths => HasStandaloneBrowser;

        /// <param name="title">Dialog title. Ignored by the Storage Access Framework, which titles
        /// its own dialogs.</param>
        /// <param name="extensionsCsv">Comma-separated extensions without dots, e.g. "png,jpg,jpeg"</param>
        /// <returns>The chosen location, or null if unsupported/cancelled.</returns>
        public async UniTask<string> OpenFileAsync(string title, string extensionsCsv)
        {
            var native = NativeStorageProvider.Available;
            if (native != null)
            {
                if (!await ConsentedAsync()) return null;
                return await native.PickFileAsync(extensionsCsv);
            }

            if (!HasStandaloneBrowser)
            {
                LogUnsupported("file picker");
                return null;
            }

            var extensions = new[] { new ExtensionFilter(string.Empty, extensionsCsv.Split(',')) };
            var paths = StandaloneFileBrowser.OpenFilePanel(title, string.Empty, extensions, false);
            return paths.Length > 0 ? paths[0] : null;
        }

        /// <param name="title">Dialog title. Ignored by the Storage Access Framework.</param>
        /// <returns>The chosen folder location, or null if unsupported/cancelled.</returns>
        public async UniTask<string> PickFolderAsync(string title)
        {
            var native = NativeStorageProvider.Available;
            if (native != null)
            {
                if (!await ConsentedAsync()) return null;
                return await native.PickFolderAsync(null);
            }

            if (!HasStandaloneBrowser)
            {
                LogUnsupported("folder picker");
                return null;
            }

            var paths = StandaloneFileBrowser.OpenFolderPanel(title, string.Empty, false);
            return paths.Length > 0 ? paths[0] : null;
        }

        // The only picker naming a file that does not exist yet, hence a default name. The extension is
        // passed WITHOUT its dot, like OpenFile's; SAF wants it ON the name.

        /// <param name="title">Dialog title. Ignored by the Storage Access Framework.</param>
        /// <param name="defaultName">File name offered in the dialog, without an extension</param>
        /// <param name="extensionWithoutDot">e.g. "gz" - a compound one is not a filter, see below</param>
        /// <returns>The chosen location, or null if unsupported/cancelled.</returns>
        public async UniTask<string> SaveFileAsync(string title, string defaultName, string extensionWithoutDot)
        {
            var native = NativeStorageProvider.Available;
            if (native != null)
            {
                if (!await ConsentedAsync()) return null;
                return await native.SaveFileAsync(defaultName + "." + extensionWithoutDot);
            }

            if (!HasStandaloneBrowser)
            {
                LogUnsupported("save dialog");
                return null;
            }

            var path = StandaloneFileBrowser.SaveFilePanel(title, string.Empty, defaultName, extensionWithoutDot);
            return string.IsNullOrEmpty(path) ? null : path;
        }

        /// <summary> Reveals a folder in the OS file explorer (Explorer/Finder/xdg-open). </summary>
        public void OpenFolder(string path)
        {
            if (!CanRevealFolder)
            {
                LogUnsupported("folder reveal");
                return;
            }

            PathUtils.OpenFolder(path);
        }

        // The flag is written only on ACCEPT. A player who backs out is asked again next time,
        // which is the point of a rationale - it is an explanation, not a one-shot gate they can
        // lock themselves out of by tapping the wrong button once.
        private async UniTask<bool> ConsentedAsync()
        {
            if (_consent == null) return true;
            if (PlayerPrefs.GetInt(ConsentShownKey, 0) != 0) return true;

            if (!await _consent.AskAsync()) return false;

            PlayerPrefs.SetInt(ConsentShownKey, 1);
            PlayerPrefs.Save();
            return true;
        }

        private static void LogUnsupported(string what)
            => BHLogger.LogWarning<FileSystemService>($"No native {what} on this platform.");
    }
}