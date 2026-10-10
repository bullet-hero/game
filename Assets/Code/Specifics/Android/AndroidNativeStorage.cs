using System.Collections.Generic;
using System.IO;
using BH.SDK.Services.Content;
using BH.Services.Shared.Storage;
using BH.Specifics.Shared.Storage;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace BH.Specifics.Android
{
    // Thin: translates INativeStorage's vocabulary into ISafNative's. It owns the temp root because
    // SafContentStore is free of Unity calls. A document picked for READING gets no persisted grant: the
    // bytes are copied within the same gesture; only a folder is remembered.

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

        // Deliberately duplicated from the store: those are private to a rooted store, and these serve one
        // picked document that belongs to no store.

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
