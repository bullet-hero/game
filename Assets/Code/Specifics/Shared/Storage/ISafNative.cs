using System.Collections.Generic;
using Cysharp.Threading.Tasks;

namespace BH.Specifics.Shared.Storage
{
    // WHAT THE ANDROID SIDE CAN DO, stated without a single `AndroidJavaObject` in a signature - and
    // that omission is the whole point of the type. `SafContentStore` is written against this, so it
    // compiles and is tested on a machine with no device attached, exactly as `SteamWorkshopPath` is
    // tested with no Steam client. `Specifics.Android` supplies the one implementation that is real.
    //
    // IT MIRRORS `BHStorage.java` ONE FOR ONE. Anything added here needs a Java method behind it and
    // vice versa; that is why the members are as small and as dumb as they are.
    //
    // BYTES MOVE THROUGH A FILE, NOT THROUGH A STREAM, and that is a decision rather than a
    // limitation: a Java `InputStream` cannot become a .NET `Stream` without marshalling every read
    // across JNI, while `ReadToFile`/`WriteFromFile` cross the boundary once per FILE and let Java
    // run the copy loop. The store stages through `Application.temporaryCachePath` on both sides,
    // which also hands `LevelArchiveReader` the SEEKABLE stream it requires and cannot get from a
    // content provider.
    //
    // EVERYTHING BELOW THE PICKERS IS CALLED OFF THE MAIN THREAD. `LevelArchiveService` runs its
    // whole pipeline through `UniTask.RunOnThreadPool`, so an implementation owes JNI thread
    // attachment; the pickers are the opposite and must be awaited on the main thread, since they
    // start an Activity.

    /// <summary> One entry of a folder in the Storage Access Framework. </summary>
    public readonly struct SafEntry
    {
        /// <summary> The entry's display name - one path segment, never a path. </summary>
        public readonly string Name;

        /// <summary> The document uri this entry is addressed by. </summary>
        public readonly string Uri;

        /// <summary> Whether this entry holds other entries. </summary>
        public readonly bool IsDirectory;

        public SafEntry(string name, string uri, bool isDirectory)
        {
            Name = name;
            Uri = uri;
            IsDirectory = isDirectory;
        }
    }

    /// <summary> A folder the player has granted access to, still valid. </summary>
    public readonly struct SafGrant
    {
        /// <summary> The folder's display name, for a settings row to show. </summary>
        public readonly string Name;

        /// <summary> The tree uri the grant was taken on. </summary>
        public readonly string TreeUri;

        public SafGrant(string name, string treeUri)
        {
            Name = name;
            TreeUri = treeUri;
        }
    }

    /// <summary> The Android Storage Access Framework, as the few operations this project needs. </summary>
    public interface ISafNative
    {
        /// <summary> Whether this is a device that can actually answer. False in the Editor and on
        /// every platform but Android, so a caller never has to ask what it is running on. </summary>
        bool IsAvailable { get; }

        #region Pickers - main thread only, each starts a system Activity

        /// <summary> Opens the system folder picker and takes a persistable grant on the answer.
        /// Null when the player backed out. </summary>
        UniTask<string> PickTreeAsync(string initialTreeUri);

        /// <summary> Opens the system file picker. Null when the player backed out. </summary>
        /// <param name="mimeTypes">MIME types to offer, or null for everything.</param>
        UniTask<string> PickDocumentAsync(string[] mimeTypes);

        /// <summary> Opens the system "save as" picker. Null when the player backed out. </summary>
        UniTask<string> CreateDocumentAsync(string defaultName, string mimeType);

        #endregion

        #region Grants

        /// <summary> Every folder grant this app still holds, newest first. Never null. </summary>
        IReadOnlyList<SafGrant> ListPersisted();

        /// <summary> Gives a folder grant back. Removing one that is already gone is not an error. </summary>
        void ReleasePersisted(string treeUri);

        #endregion

        #region Tree - callable from any thread

        /// <summary> The display name of a document or tree uri, or null. </summary>
        string DisplayName(string uri);

        /// <summary> The child of <paramref name="parentUri"/> called <paramref name="name"/>, or
        /// null when there is none. </summary>
        string ChildUri(string parentUri, string name);

        /// <summary> Every entry directly inside a folder. Never null; empty for a folder with
        /// nothing in it and for one that cannot be read. </summary>
        IReadOnlyList<SafEntry> ListChildren(string parentUri);

        /// <summary> Whether a uri resolves to a folder. False for a document and for nothing. </summary>
        bool IsDirectory(string uri);

        /// <summary> Whether a uri resolves to anything at all. </summary>
        bool Exists(string uri);

        /// <summary> Size of a document in bytes, or -1 when it cannot be read. </summary>
        long Length(string uri);

        /// <summary> Creates a document inside a folder and returns its uri. </summary>
        string CreateFile(string parentUri, string name, string mimeType);

        /// <summary> Creates a folder inside a folder and returns its uri. </summary>
        string CreateDirectory(string parentUri, string name);

        /// <summary> Removes a document or folder. Removing one that is gone is not an error. </summary>
        void Delete(string uri);

        /// <summary> Copies a document's bytes into a local file, replacing it. </summary>
        void ReadToFile(string uri, string destinationPath);

        /// <summary> Copies a local file's bytes into a document, replacing its contents. </summary>
        void WriteFromFile(string uri, string sourcePath);

        #endregion
    }
}
