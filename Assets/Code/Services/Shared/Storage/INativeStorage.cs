using System.Collections.Generic;
using System.IO;
using BH.SDK.Services.Content;
using Cysharp.Threading.Tasks;

namespace BH.Services.Shared.Storage
{
    // THE SEAM `Specifics.Android` FILLS, and the reason it can be filled at all. `Specifics` sits
    // ABOVE `Services` and may never be named from here, so the channel back down is a delegate this
    // layer owns and that layer installs itself into on startup - the shape
    // `SteamWorkshopSourceProvider` already carries, for the same reason and with the same default:
    // "there is no native storage", which is what every desktop build means.
    //
    // IT SPEAKS ONLY IN `string`, `Stream` AND `IContentStore`. Nothing about SAF, content uris,
    // document providers or JNI reaches this assembly - a location is a string whose kind
    // `PickedLocation` answers, and what is behind it is the implementor's business. That is what
    // keeps the whole Android stack out of eleven builds that will never run it.
    //
    // THE PICKERS ARE ASYNC AND THE IO IS NOT, and the asymmetry is real rather than cosmetic. A
    // picker starts a system Activity and answers frames later, on the main thread; the IO runs
    // inside `LevelPackageService`'s `UniTask.RunOnThreadPool`, synchronously, once per file. An
    // implementor owes thread attachment on the second group and owes main-thread marshalling on the
    // first.

    /// <summary> Native file-system access this platform offers beyond <c>System.IO</c>. </summary>
    public interface INativeStorage
    {
        /// <summary> Whether this really can answer. False in the Editor even under an Android build
        /// target, so nothing downstream has to ask what it is running on. </summary>
        bool IsAvailable { get; }

        #region Pickers - awaited on the main thread

        /// <summary> Opens the system folder picker and keeps access to the answer across restarts.
        /// Null when the player backed out. </summary>
        /// <param name="initialLocation">Where to open, best effort. May be null.</param>
        UniTask<string> PickFolderAsync(string initialLocation);

        /// <summary> Opens the system file picker. Null when the player backed out. </summary>
        /// <param name="extensionsCsv">Comma-separated, without dots ("png,jpg,jpeg").</param>
        UniTask<string> PickFileAsync(string extensionsCsv);

        /// <summary> Opens the system "save as" picker. Null when the player backed out. </summary>
        /// <param name="defaultName">Name offered, including its extension.</param>
        UniTask<string> SaveFileAsync(string defaultName);

        #endregion

        #region Access already granted

        /// <summary> Every folder this app still holds access to, newest first. Never null. </summary>
        IReadOnlyList<NativeStorageGrant> ListGrants();

        /// <summary> Gives one folder's access back. Releasing one that is gone is not an error. </summary>
        void ReleaseGrant(string location);

        #endregion

        #region Opening what was picked

        /// <summary> Whether this location names a folder rather than a document. </summary>
        bool IsFolder(string location);

        /// <summary> What this location is CALLED - one name, never a path. A document uri carries
        /// no file name any path API can read, and a copy into the level folder needs one. </summary>
        string DisplayName(string location);

        /// <summary> A store over a picked folder. </summary>
        IContentStore OpenFolderStore(string location, string name);

        /// <summary> A readable, SEEKABLE stream over a picked document. </summary>
        Stream OpenReadStream(string location);

        /// <summary> A writable stream over a picked document, complete once it is disposed. </summary>
        Stream OpenWriteStream(string location);

        #endregion
    }

    /// <summary> One folder the player has granted access to. </summary>
    public readonly struct NativeStorageGrant
    {
        /// <summary> The folder's display name, for a settings row to show. </summary>
        public readonly string Name;

        /// <summary> The location the grant was taken on, for releasing it again. </summary>
        public readonly string Location;

        public NativeStorageGrant(string name, string location)
        {
            Name = name;
            Location = location;
        }
    }
}
