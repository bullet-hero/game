using System.Collections.Generic;
using System.IO;
using BH.SDK.Services.Content;
using BH.Services.Shared.Storage;
using BH.Specifics.Shared.Storage;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace BH.Specifics.Android
{
    // WHAT `Services` ACTUALLY GETS, and it is deliberately thin: it translates the vocabulary
    // `INativeStorage` is written in (a location string, a comma-separated extension list) into the
    // one `ISafNative` is written in (a document uri, MIME types), and hands back the store and the
    // streams `SafContentStore` already knows how to build.
    //
    // IT OWNS THE TEMP ROOT, because `Application.temporaryCachePath` is a Unity call and
    // `SafContentStore` is deliberately free of one - that is what lets the store be tested against
    // a fake with no engine around it. The folder is the OS's own cache directory, which Android is
    // free to clear whenever it likes: everything staged there is in flight for the length of one
    // stream and is deleted on `Dispose` either way.
    //
    // A DOCUMENT PICKED FOR READING GETS NO PERSISTED GRANT, and that is correct rather than an
    // omission: `ACTION_OPEN_DOCUMENT`'s grant lasts until the device restarts, which outlives every
    // use this project has for it - the bytes are copied into the level folder within the same
    // gesture. Only a FOLDER is worth remembering, and that one the picker fragment persists.

    /// <summary> Android's half of <see cref="INativeStorage"/>. </summary>
    internal sealed class AndroidNativeStorage : INativeStorage
    {
        private readonly ISafNative _native;

        public AndroidNativeStorage(ISafNative native) => _native = native;

        public bool IsAvailable => _native.IsAvailable;

        #region Pickers

        public UniTask<string> PickFolderAsync(string initialLocation)
            => _native.PickTreeAsync(PickedLocation.IsContentUri(initialLocation) ? initialLocation : null);

        public UniTask<string> PickFileAsync(string extensionsCsv)
            => _native.PickDocumentAsync(SafMimeTypes.ForExtensionsCsv(extensionsCsv));

        public UniTask<string> SaveFileAsync(string defaultName)
            => _native.CreateDocumentAsync(defaultName, SafMimeTypes.ForFileName(defaultName));

        #endregion

        #region Grants

        public IReadOnlyList<NativeStorageGrant> ListGrants()
        {
            var persisted = _native.ListPersisted();
            var grants = new List<NativeStorageGrant>(persisted.Count);
            foreach (var grant in persisted)
                grants.Add(new NativeStorageGrant(grant.Name, grant.TreeUri));

            return grants;
        }

        public void ReleaseGrant(string location) => _native.ReleasePersisted(location);

        #endregion

        #region Opening

        public bool IsFolder(string location) => _native.IsDirectory(location);

        public string DisplayName(string location) => _native.DisplayName(location);

        public IContentStore OpenFolderStore(string location, string name)
            => new SafContentStore(_native, location, TempRoot, name);

        public Stream OpenReadStream(string location)
        {
            var staged = NewTempPath();
            _native.ReadToFile(location, staged);
            return new StagedReadStream(staged);
        }

        public Stream OpenWriteStream(string location)
            => new StagedWriteStream(NewTempPath(), _native, location);

        #endregion

        private static string TempRoot => Path.Combine(Application.temporaryCachePath, "saf");

        private static string NewTempPath()
        {
            Directory.CreateDirectory(TempRoot);
            return Path.Combine(TempRoot, "doc_" + System.Guid.NewGuid().ToString("N"));
        }

        // The store has its own copies of these two, and the duplication is deliberate: those are
        // private to a rooted store and these serve a single picked document that belongs to no
        // store at all (the `.tar.gz` an export writes, the package an import reads). Sharing them
        // would mean exposing a store's internals to make one file work.

        /// <summary> A staged copy of a document, deleted when the reader is done. </summary>
        private sealed class StagedReadStream : FileStream
        {
            private readonly string _path;
            private bool _cleaned;

            public StagedReadStream(string path)
                : base(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true)
                => _path = path;

            protected override void Dispose(bool disposing)
            {
                base.Dispose(disposing);
                if (_cleaned) return;
                _cleaned = true;

                try
                {
                    if (File.Exists(_path)) File.Delete(_path);
                }
                catch (IOException)
                {
                    // Litter in a cache directory the OS clears, not a failed read.
                }
            }
        }

        /// <summary> A staged file that becomes the document's contents when it is disposed. </summary>
        private sealed class StagedWriteStream : FileStream
        {
            private readonly string _path;
            private readonly ISafNative _native;
            private readonly string _uri;
            private bool _committed;

            public StagedWriteStream(string path, ISafNative native, string uri)
                : base(path, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true)
            {
                _path = path;
                _native = native;
                _uri = uri;
            }

            protected override void Dispose(bool disposing)
            {
                base.Dispose(disposing);
                if (_committed) return;
                _committed = true;

                try
                {
                    _native.WriteFromFile(_uri, _path);
                }
                finally
                {
                    try
                    {
                        if (File.Exists(_path)) File.Delete(_path);
                    }
                    catch (IOException)
                    {
                        // See StagedReadStream.
                    }
                }
            }
        }
    }
}
