using BH.Core.Utils;
using BH.Services.Shared.Storage;
using BH.Services.Shared.ViewsUnmanaged;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using SFB;
using UnityEngine;

namespace BH.Services.GameEditor.Services
{
    // OS-LEVEL FILE SYSTEM ACCESS, and it now has TWO backends rather than one platform test. The
    // vendored Standalone File Browser answers on Windows/Mac/Linux and the Editor; Android answers
    // through `NativeStorageProvider`, i.e. the Storage Access Framework. Everything else still gets
    // nothing, and says so.
    //
    // ONE BOOL BECAME FOUR CAPABILITIES, because Android can do some of this and not the rest. A
    // single `IsSupported` had to answer "can I pick a file" and "is the answer a real path" at
    // once, and on Android those differ: the picker works, the path does not exist. Greying a button
    // on the wrong one of those either hides a feature that works or offers one that silently fails.
    //
    //   CanPickFile / CanPickFolder / CanSaveFile - is there a picker at all
    //   CanRevealFolder                           - can a folder be shown in an OS file browser
    //   CanUseRawPaths                            - is what a picker returns a `System.IO` path
    //
    // `CanUseRawPaths` IS THE ONE THAT GATES A FEATURE RATHER THAN A BUTTON. Afterbeat folders are
    // read and written with `Directory.EnumerateFiles`/`File.ReadAllText` throughout, so that whole
    // interop is desktop-only until it is rewritten against `IContentStore`; asking this is how it
    // says so honestly instead of failing at the first `File.Exists`.
    //
    // THE PICKERS ARE ASYNC NOW, and that is forced rather than chosen: SAF answers through an
    // Activity result, frames after the call. The desktop path completes synchronously inside the
    // returned `UniTask`, so nothing about a desktop gesture changed.
    //
    // WHAT COMES BACK IS A LOCATION, NOT ALWAYS A PATH - on Android it is a `content://` uri. The
    // only thing allowed to open one is `Services.Shared`'s `PickedLocationStores`; anything here
    // that hands the string to `System.IO` is a bug on Android and must ask `CanUseRawPaths` first.

    /// <summary> OS-level file system access: native pickers, and revealing a folder in the OS file
    /// browser. </summary>
    public class FileSystemService
    {
        // ANDROID HAS NO STORAGE PERMISSION TO REQUEST, so the closest honest thing to a permission
        // rationale is this: explain what a folder grant is ONCE, before the first system picker of
        // the install, and let the player back out of it. `StorageConsentView` is the window; what
        // lives here is only whether it has been shown.
        //
        // `PlayerPrefs` RATHER THAN `UserSettings`, deliberately. Nothing about Android's grants is
        // stored in the settings file - the system is the only source of truth for them - so putting
        // one flag about them there would be the first thing in it the SDK has no business carrying,
        // and would move a model generation for a bool the game could recompute by asking.
        //
        // It gates the PICKERS ONLY. `CanPickFile` and friends stay true either way: what the player
        // declines is this attempt, not the feature, and a greyed button afterwards would be a
        // permanent answer to a one-off question.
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

        // The only picker here that names a file that does not exist yet, which is why it takes a
        // default name: an export offers one rather than making the author invent it, and the OS
        // dialog is where they overrule it. The extension is handed over WITHOUT its dot, like
        // OpenFile's, since that is what the plugin's filter type takes - the Storage Access
        // Framework wants it ON the name instead, which is the one place the two differ.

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