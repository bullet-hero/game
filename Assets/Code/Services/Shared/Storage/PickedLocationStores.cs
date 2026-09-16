using System.IO;
using BH.SDK.Services.Content;

namespace BH.Services.Shared.Storage
{
    // THE ONE PLACE A PICKER'S ANSWER TURNS INTO SOMETHING READABLE, and that exclusivity is what
    // makes `FileSystemService` allowed to keep returning a bare `string` at all. The string can lie
    // about being a path - on Android it is a `content://` uri - and the guard against that is not a
    // type, it is that everything which opens one comes through here.
    //
    // WHAT IT REPLACED were four literals inside `LevelArchiveService`: two `new FileStream(...)`,
    // one `new DirectoryContentStore(...)` and a `Directory.Exists`. Each was correct and each was a
    // silent no-op the moment the path it was handed was a uri.
    //
    // A PATH ALWAYS TAKES THE DESKTOP BRANCH, even on Android. A build can perfectly well pick up a
    // real path from its own `persistentDataPath`, and there is no reason to push that through a
    // document provider; `PickedLocation` is what decides, and it decides on the string alone.

    /// <summary> Opens whatever a file picker handed back - a real path or a native uri. </summary>
    public static class PickedLocationStores
    {
        /// <summary> What this location is CALLED - one name with its extension, never a path.
        /// A path answers with its file name; a document uri has to ask whoever owns it. Null when
        /// nothing can say. </summary>
        public static string DisplayName(string location)
        {
            if (string.IsNullOrWhiteSpace(location)) return null;
            if (PickedLocation.IsPath(location)) return Path.GetFileName(location);

            return NativeStorageProvider.Available?.DisplayName(location);
        }

        /// <summary> Whether this location names a folder rather than a file. </summary>
        public static bool IsFolder(string location)
        {
            if (string.IsNullOrWhiteSpace(location)) return false;
            if (PickedLocation.IsPath(location)) return Directory.Exists(location);

            var native = NativeStorageProvider.Available;
            return native != null && native.IsFolder(location);
        }

        /// <summary> A store over a picked folder, creating it when it is a path that does not exist
        /// yet - which is what <see cref="DirectoryContentStore"/> has always done on a write. Null
        /// when the location is a uri and nothing can open one. </summary>
        public static IContentStore OpenFolderStore(string location, string name)
        {
            if (string.IsNullOrWhiteSpace(location)) return null;
            if (PickedLocation.IsPath(location)) return new DirectoryContentStore(location, name);

            return NativeStorageProvider.Available?.OpenFolderStore(location, name);
        }

        /// <summary> A readable, seekable stream over a picked document. Null when the location is a
        /// uri and nothing can open one. </summary>
        public static Stream OpenReadStream(string location)
        {
            if (string.IsNullOrWhiteSpace(location)) return null;
            if (PickedLocation.IsPath(location))
                return new FileStream(location, FileMode.Open, FileAccess.Read, FileShare.Read,
                    81920, useAsync: true);

            return NativeStorageProvider.Available?.OpenReadStream(location);
        }

        /// <summary> A writable stream over a picked document, replacing whatever was there. The
        /// document is complete once the stream is disposed. Null when the location is a uri and
        /// nothing can open one. </summary>
        public static Stream OpenWriteStream(string location)
        {
            if (string.IsNullOrWhiteSpace(location)) return null;
            if (PickedLocation.IsPath(location))
                return new FileStream(location, FileMode.Create, FileAccess.Write, FileShare.None,
                    81920, useAsync: true);

            return NativeStorageProvider.Available?.OpenWriteStream(location);
        }

        /// <summary> Copies a picked document into a local file, so a consumer that genuinely needs
        /// a path (an image decoder, an audio loader, a generator parameter) can be handed one.
        /// Returns false when the source could not be opened. </summary>
        public static bool CopyToFile(string location, string destinationPath)
        {
            using var source = OpenReadStream(location);
            if (source == null) return false;

            var directory = Path.GetDirectoryName(destinationPath);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

            using var destination = new FileStream(destinationPath, FileMode.Create,
                FileAccess.Write, FileShare.None, 81920, useAsync: false);
            source.CopyTo(destination, 81920);
            return true;
        }
    }
}
